import asyncio
import logging
import os
import threading
from typing import Optional

import grpc

from app.config import settings
from app.grpc_gen import embedding_pb2, embedding_pb2_grpc

logger = logging.getLogger(__name__)


class EmbeddingModelHolder:
    """Thread-safe lazy/startup loader for the BGE-M3 SentenceTransformer model."""

    def __init__(self) -> None:
        self._model = None
        self._lock = threading.Lock()

    def load(self) -> None:
        if self._model is not None:
            return
        with self._lock:
            if self._model is not None:
                return
            os.environ.setdefault("HF_HOME", settings.hf_home)
            from sentence_transformers import SentenceTransformer

            logger.info("Loading embedding model %s from HF_HOME=%s...", settings.embedding_model, os.environ.get("HF_HOME"))
            self._model = SentenceTransformer(
                settings.embedding_model,
                device="cpu",
                local_files_only=True,
            )
            logger.info("Embedding model %s loaded.", settings.embedding_model)

    def encode_one(self, text: str) -> list[float]:
        if self._model is None:
            self.load()
        vec = self._model.encode(text, normalize_embeddings=True, show_progress_bar=False)
        return [float(x) for x in vec]

    def encode_batch(self, texts: list[str]) -> list[list[float]]:
        if not texts:
            return []
        if self._model is None:
            self.load()
        vecs = self._model.encode(texts, batch_size=32, normalize_embeddings=True, show_progress_bar=False)
        return [[float(x) for x in v] for v in vecs]


_model_holder = EmbeddingModelHolder()


class EmbeddingServicer(embedding_pb2_grpc.EmbeddingServiceServicer):
    async def Embed(self, request: embedding_pb2.EmbedRequest, context: grpc.aio.ServicerContext) -> embedding_pb2.EmbedResponse:
        text = (request.text or "").strip()
        if not text:
            await context.abort(grpc.StatusCode.INVALID_ARGUMENT, "text must not be empty")
        vector = await asyncio.to_thread(_model_holder.encode_one, text)
        return embedding_pb2.EmbedResponse(vector=vector)

    async def EmbedBatch(
        self, request: embedding_pb2.EmbedBatchRequest, context: grpc.aio.ServicerContext
    ) -> embedding_pb2.EmbedBatchResponse:
        texts = [t.strip() for t in request.texts if t and t.strip()]
        if not texts:
            return embedding_pb2.EmbedBatchResponse(embeddings=[])
        vectors = await asyncio.to_thread(_model_holder.encode_batch, texts)
        return embedding_pb2.EmbedBatchResponse(
            embeddings=[embedding_pb2.EmbedResponse(vector=v) for v in vectors]
        )


async def start_grpc_server() -> grpc.aio.Server:
    await asyncio.to_thread(_model_holder.load)
    server = grpc.aio.server()
    embedding_pb2_grpc.add_EmbeddingServiceServicer_to_server(EmbeddingServicer(), server)
    listen_addr = f"0.0.0.0:{settings.grpc_port}"
    server.add_insecure_port(listen_addr)
    await server.start()
    logger.info("Embedding gRPC server listening on %s", listen_addr)
    return server


async def stop_grpc_server(server: Optional[grpc.aio.Server]) -> None:
    if server is not None:
        await server.stop(grace=5)
        logger.info("Embedding gRPC server stopped.")
