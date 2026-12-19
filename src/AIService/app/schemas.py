from typing import Any, Dict, List, Literal, Optional
from pydantic import BaseModel, Field


class ChatMessage(BaseModel):
    """A single chat message."""
    role: str = Field(description="Role: 'user', 'assistant', or 'system'")
    content: str = Field(description="Content of the message")


class ChatPageContext(BaseModel):
    """Current storefront page context injected from WebApp."""
    current_product_id: Optional[str] = Field(None, description="Product UUID or seoName currently viewed by the user")
    current_category: Optional[str] = Field(None, description="Category seoName currently browsed by the user")


class ChatRequest(BaseModel):
    """Incoming chat request."""
    message: str = Field(..., description="User question or message")
    session_id: Optional[str] = Field(None, description="Optional session or conversation ID")
    history: Optional[List[ChatMessage]] = Field(default=[], description="Previous conversation turns")
    context: Optional[ChatPageContext] = Field(None, description="Optional current page context from WebApp")


class ChatResponse(BaseModel):
    """Outgoing chat response."""
    reply: str = Field(..., description="Agent reply message")
    session_id: Optional[str] = Field(None, description="Session or conversation ID")
    model: str = Field(..., description="LLM model used")
    extracted_search: Optional[Dict[str, Any]] = Field(None, description="Extracted search parameters if tool was called")
    products: Optional[List[Dict[str, Any]]] = Field(default=[], description="List of matched products with details for UI cards")
    orders: Optional[List[Dict[str, Any]]] = Field(default=[], description="List of matched orders with details for UI cards")


class ProductSearchQuery(BaseModel):
    """Structured search parameters for PC components and gaming gear in the catalog."""
    keyword: Optional[str] = Field(
        default=None,
        description=(
            "Product name/model or core use-case/feature query for hybrid keyword + semantic search "
            "(e.g., 'RTX 4060', 'i5 13400F', 'bàn phím không dây nhỏ gọn', 'card amd màu trắng'). "
            "Omit price, sorting, and filler words."
        )
    )
    category: Optional[Literal[
        "vga", "cpu", "mainboard", "ram", "ssd", "hdd",
        "psu", "case", "cooler", "monitor", "keyboard", "mouse", "headset"
    ]] = Field(
        default=None,
        description="Hardware category type"
    )
    brand: Optional[str] = Field(
        default=None,
        description=(
            "Manufacturer/board-partner brand (e.g., 'ASUS', 'MSI', 'GIGABYTE', 'Intel', 'Corsair', 'Logitech', 'DareU', 'Razer'). "
            "For GPUs (vga), do NOT set 'AMD' or 'NVIDIA' as brand—put them in keyword instead."
        )
    )
    min_price: Optional[int] = Field(
        default=None,
        description="Minimum price in VND (e.g., 5000000)"
    )
    max_price: Optional[int] = Field(
        default=None,
        description="Maximum price in VND (e.g., 25000000)"
    )
    specs: Optional[Dict[str, Any]] = Field(
        default=None,
        description=(
            "Normalized technical spec filters by category. Use flat scalar values (string/number/bool) "
            "or string comparison prefixes '>=', '<=', '>', '<' for numeric ranges (e.g., 'refresh_hz': '>=165', 'wattage_w': '>=750').\n"
            "- VGA: gpu_chip, vram_gb, recommended_psu_w\n"
            "- CPU: cpu_vendor, series, socket, cores, has_igpu\n"
            "- Mainboard: socket, chipset, ram_type, form_factor (ATX|E-ATX|ITX|mATX), wifi\n"
            "- RAM: ram_type, capacity_gb, speed_mhz\n"
            "- SSD: capacity_gb, form_factor (2.5\"|M.2), interface (NVMe|SATA)\n"
            "- PSU: wattage_w, efficiency (white|bronze|silver|gold|platinum|titanium), modular (full|semi|non)\n"
            "- Monitor: screen_inch, resolution (FHD|2K|4K|5K|UWQHD|DQHD|WUXGA), refresh_hz, panel (IPS|OLED|QD-OLED|TN|VA)\n"
            "- Case: case_type (Full Tower|Mid Tower|Micro Tower|Mini Tower|Mini Itx|Itx), color (black|white|silver|gray|red|pink|blue), supported_forms\n"
            "- Cooler: cooler_type (aio|air|case_fan), radiator_mm, supported_sockets"
        )
    )
    sort_by: Optional[Literal["name_asc", "price_asc", "price_desc"]] = Field(
        default=None,
        description="Only set when the user explicitly requests sorting (e.g., cheapest -> 'price_asc', most expensive -> 'price_desc', alphabetical -> 'name_asc'). Leave null otherwise."
    )
    limit: int = Field(
        default=6,
        ge=1,
        le=8,
        description="Number of products to return (default 6, max 8)"
    )


class ProductSearchItem(BaseModel):
    """Individual product search result item."""
    id: str
    name: str
    seo_name: str
    brand: Optional[str] = None
    category: Optional[str] = None
    price: int = 0
    quantity: int = 0
    image_url: Optional[str] = None
    specifications: Optional[str] = None
    specs_normalized: Optional[str] = None
    description: Optional[str] = None
    status: str = "ACTIVE"


class ProductSearchResult(BaseModel):
    """Paginated product search response from Catalog API."""
    page_index: int
    page_size: int
    count: int
    data: List[ProductSearchItem] = []


class HealthResponse(BaseModel):
    """Service health response."""
    status: str = "ok"
    app_name: str
    gemini_model: str
    api_key_configured: bool
    catalog_api_url: str
