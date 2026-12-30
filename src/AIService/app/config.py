import os
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    """Application settings loaded from environment or .env file."""

    app_name: str = "PC Part Market AI Support Service"
    host: str = "0.0.0.0"
    port: int = 8000
    debug: bool = True

    # AI Provider: "google" or "openai"
    ai_provider: str = "google"

    # Google Gemini API Settings
    gemini_api_key: str = ""
    google_api_key: str = ""
    gemini_model: str = "google:gemini-flash-latest"

    # OpenAI API Settings
    openai_api_key: str = ""
    openai_model: str = "gpt-6-luna"

    def get_active_provider_info(self) -> tuple[str, bool]:
        if self.ai_provider == "openai":
            return self.openai_model, bool(self.openai_api_key)
        return self.gemini_model, bool(self.gemini_api_key or self.google_api_key)

    # Catalog, Search & Ordering API Service URLs
    catalog_api_base_url: str = "http://localhost:5222"
    catalog_grpc_url: str = "localhost:5232"
    search_grpc_url: str = "localhost:5257"
    ordering_api_base_url: str = "http://localhost:5224"
    ordering_grpc_url: str = "localhost:5258"

    # Redis connection URL or StackExchange.Redis connection string for chat session history
    redis_url: str = ""

    # Embedding / gRPC Settings
    grpc_port: int = 5250
    hf_home: str = r"D:\HuggingFaceCache"
    embedding_model: str = "BAAI/bge-m3"

    model_config = SettingsConfigDict(
        env_file=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), ".env"),
        env_file_encoding="utf-8",
        extra="ignore",
    )


settings = Settings()

# Support both GEMINI_API_KEY and GOOGLE_API_KEY environment variables
effective_gemini_key = settings.gemini_api_key or settings.google_api_key
if effective_gemini_key:
    os.environ["GEMINI_API_KEY"] = effective_gemini_key
    os.environ["GOOGLE_API_KEY"] = effective_gemini_key
if settings.openai_api_key:
    os.environ["OPENAI_API_KEY"] = settings.openai_api_key
