import os
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    """Application settings loaded from environment or .env file."""

    app_name: str = "PC Part Market AI Support Service"
    host: str = "0.0.0.0"
    port: int = 8000
    debug: bool = True

    # AI Provider: "deepseek", "google", or "openai"
    ai_provider: str = "google"

    # DeepSeek API Configuration
    deepseek_api_key: str = ""
    deepseek_base_url: str = "https://api.deepseek.com"
    deepseek_model: str = "deepseek-flash"

    # Google Gemini API Settings
    gemini_api_key: str = ""
    google_api_key: str = ""
    gemini_model: str = "google:gemini-flash-latest"

    # OpenAI API Settings
    openai_api_key: str = ""
    openai_model: str = "gpt-6-luna"

    def get_active_provider_info(self) -> tuple[str, bool]:
        if self.ai_provider == "deepseek":
            return self.deepseek_model, bool(self.deepseek_api_key)
        if self.ai_provider == "openai":
            return self.openai_model, bool(self.openai_api_key)
        return self.gemini_model, bool(self.gemini_api_key or self.google_api_key)

    # Catalog, Inventory & Ordering API Service URLs
    catalog_api_base_url: str = "http://localhost:5222"
    inventory_api_base_url: str = ""
    ordering_api_base_url: str = "http://localhost:5224"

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
if settings.deepseek_api_key:
    os.environ["DEEPSEEK_API_KEY"] = settings.deepseek_api_key
if settings.openai_api_key:
    os.environ["OPENAI_API_KEY"] = settings.openai_api_key
