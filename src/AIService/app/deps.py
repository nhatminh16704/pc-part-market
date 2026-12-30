from dataclasses import dataclass, field
from typing import Any, Optional


@dataclass
class ChatDeps:
    """Dependencies passed into the agent run to collect tool execution context."""
    auth_token: Optional[str] = None
    retrieved_products: list[dict[str, Any]] = field(default_factory=list)
    product_batches: list[list[dict[str, Any]]] = field(default_factory=list)
    retrieved_orders: list[dict[str, Any]] = field(default_factory=list)
    empty_search_count: int = 0

    def get_balanced_products(self, max_cards: int = 8) -> list[dict[str, Any]]:
        if len(self.product_batches) <= 1:
            return self.retrieved_products[:max_cards]

        balanced: list[dict[str, Any]] = []
        seen_ids: set[Any] = set()
        max_len = max((len(b) for b in self.product_batches), default=0)

        for idx in range(max_len):
            for batch in self.product_batches:
                if idx >= len(batch):
                    continue
                item = batch[idx]
                pid = item.get("id")
                if pid is not None and pid in seen_ids:
                    continue
                if pid is not None:
                    seen_ids.add(pid)
                balanced.append(item)
                if len(balanced) >= max_cards:
                    return balanced

        return balanced
