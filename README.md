# PC Part Market

A microservices-based e-commerce platform for PC hardware and gaming peripherals, orchestrated with **.NET Aspire** and featuring an **AI shopping assistant** powered by **FastAPI**, **PydanticAI**, and **hybrid search** (ParadeDB BM25 + `pgvector`).

---

## Architecture

```mermaid
flowchart LR
    WebApp["WebApp (React 19, :5173)"] --> Gateway["YARP API Gateway (:5220)"]
    AdminApp["AdminApp (React, :5174)"] --> Gateway
    WebApp -->|HTTP / SSE| AIService["AIService (FastAPI / PydanticAI, :8000)"]

    Gateway --> Identity["Identity.API"]
    Gateway --> Customer["Customer.API"]
    Gateway --> Catalog["Catalog.API"]
    Gateway --> Inventory["Inventory.API"]
    Gateway --> Basket["Basket.API"]
    Gateway --> Ordering["Ordering.API"]
    Gateway --> Payment["Payment.API"]
    Gateway --> Media["Media.API"]

    AIService -->|HTTP| Catalog
    AIService -->|HTTP| Inventory
    AIService -->|HTTP| Ordering
    Catalog -.->|gRPC :5250| AIService

    Identity --- Postgres[("PostgreSQL / ParadeDB (:5433)")]
    Customer --- Postgres
    Catalog --- Postgres
    Inventory --- Postgres
    Ordering --- Postgres
    Payment --- Postgres

    Basket --- Redis[("Redis")]
    Ordering --- RabbitMQ[("RabbitMQ")]
    Payment --- RabbitMQ
    Catalog --- RabbitMQ
    Inventory --- RabbitMQ
```

---

## Services

| Service | Path | Stack | Responsibility |
| --- | --- | --- | --- |
| **API Gateway** | `src/eShop.AppHost` | YARP | Reverse proxy routing all client API traffic (`:5220`) |
| **Identity.API** | `src/Identity.API` | .NET, gRPC (`:5244`) | Authentication, JWT issuance, RBAC |
| **Customer.API** | `src/Customer.API` | .NET | Customer profiles and shipping addresses |
| **Catalog.API** | `src/Catalog.API` | .NET, gRPC (`:5232`) | Products, categories, brands, banners, hybrid search (BM25 + `pgvector`), numeric/enum spec filters |
| **Inventory.API** | `src/Inventory.API` | .NET | Real-time stock availability and reservation |
| **Basket.API** | `src/Basket.API` | .NET, Redis | Shopping cart management |
| **Ordering.API** | `src/Ordering.API` | .NET | Order lifecycle, status history, ownership-checked order queries |
| **Payment.API** | `src/Payment.API` | .NET, Stripe | Online payment processing and webhook/event handling |
| **Media.API** | `src/Media.API` | .NET, Cloudinary | Signed media upload integration |
| **AIService** | `src/AIService` | Python, FastAPI (`:8000`), gRPC (`:5250`) | Streaming AI chat assistant (`PydanticAI`) and `BAAI/bge-m3` embedding server |
| **WebApp** | `src/WebApp` | React 19, TypeScript, Vite, Tailwind CSS v4 | Customer storefront and floating AI chat widget (`:5173`) |
| **AdminApp** | `src/AdminApp` | React, TypeScript, Vite | Back-office management portal (`:5174`) |

---

## Key Features

- **Hybrid Product Search:** Combines ParadeDB BM25 keyword search (`pg_search`) with `pgvector` semantic embeddings (`BAAI/bge-m3`), plus structured filtering by category, brand, price range, and normalized technical specs (including `>=`, `<=`, `>`, `<` comparisons).
- **AI Shopping Assistant (`AIService`):**
  - Real-time SSE streaming endpoint (`/api/chat/stream`) with session-scoped conversation history.
  - Tool-calling workflow across:
    - `search_products` — catalog search with live stock availability and compact LLM / rich UI card payloads.
    - `get_shop_policies` — topic-based store policies (`shipping`, `warranty`, `return_refund`, `payment`, `order_cancellation`, `installment`, `vat_invoice`, `support_contact`).
    - `get_orders` — authenticated order lookup (multi-status filtering, recent list, order detail with PII stripped and clickable order cards).
  - Multi-provider LLM support (OpenAI, DeepSeek, Google Gemini).
- **Event-Driven Microservices:** Asynchronous integration via RabbitMQ and synchronous service-to-service communication over gRPC.
- **Distributed Infrastructure:** Managed automatically via .NET Aspire with PostgreSQL (`paradedb/paradedb:latest-pg15`), Redis (+ RedisInsight), and RabbitMQ.

---

## Prerequisites

- [.NET 9 SDK](https://dot.net/download) (or newer)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (running before launch for PostgreSQL, Redis, and RabbitMQ containers)
- [Node.js](https://nodejs.org/) (for `WebApp` and `AdminApp`)
- [Python 3.12+](https://www.python.org/) (for `AIService`)

---

## Getting Started

1. **Start Docker Desktop.**

2. **Configure `AIService` environment** (`src/AIService/.env`):
   ```env
   AI_PROVIDER=openai
   OPENAI_API_KEY=<your-api-key>
   OPENAI_MODEL=gpt-6-luna
   ```
   *(You can also configure `DEEPSEEK_API_KEY` or `GEMINI_API_KEY` depending on `AI_PROVIDER`.)*

3. **Run the solution via .NET Aspire:**
   ```powershell
   dotnet run --project src/eShop.AppHost/eShop.AppHost.csproj
   ```

4. **Open the Aspire Dashboard:**
   Copy the login URL printed in the terminal:
   ```text
   Login to the dashboard at: https://localhost:19888/login?t=...
   ```
   From the dashboard you can monitor all services, logs, traces, and open:
   - **Storefront (`webapp`):** `http://localhost:5173`
   - **Admin Portal (`adminapp`):** `http://localhost:5174`
   - **API Gateway (`gateway`):** `http://localhost:5220`
   - **AI Service (`ai-service`):** `http://localhost:8000` (Swagger UI at `/docs`)

---

## Repository Structure

```text
├── src/
│   ├── eShop.AppHost/          # .NET Aspire orchestrator & YARP gateway routes
│   ├── eShop.ServiceDefaults/  # Shared telemetry, health checks, resilience defaults
│   ├── BuildingBlocks/         # Shared web, RBAC, and gRPC contracts
│   ├── Contracts/              # Integration event contracts
│   ├── Identity.API/
│   ├── Customer.API/
│   ├── Catalog.API/
│   ├── Inventory.API/
│   ├── Basket.API/
│   ├── Ordering.API/
│   ├── Ordering.Domain/
│   ├── Ordering.Infrastructure/
│   ├── Payment.API/
│   ├── Media.API/
│   ├── AIService/              # FastAPI + PydanticAI chat & gRPC embedding service
│   ├── WebApp/                 # React 19 storefront
│   └── AdminApp/               # React admin dashboard
└── tests/                      # Unit tests
```
