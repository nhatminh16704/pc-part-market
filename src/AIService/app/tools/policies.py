import json
from pathlib import Path
from typing import Any, Dict, Literal, Optional

PolicyTopic = Literal[
    "shipping",
    "warranty",
    "return_refund",
    "payment",
    "order_cancellation",
    "installment",
    "vat_invoice",
    "support_contact",
]

_POLICIES_PATH = Path(__file__).resolve().parent.parent / "data" / "shop_policies.json"
_POLICIES_CACHE: Optional[Dict[str, Any]] = None


def _load_shop_policies() -> Dict[str, Any]:
    global _POLICIES_CACHE
    if _POLICIES_CACHE is None:
        with _POLICIES_PATH.open("r", encoding="utf-8") as f:
            _POLICIES_CACHE = json.load(f)
    return _POLICIES_CACHE


def get_shop_policies(topic: PolicyTopic) -> Dict[str, Any]:
    """
    Call for official store policies by topic:
    'shipping', 'warranty', 'return_refund', 'payment', 'order_cancellation',
    'installment', 'vat_invoice', or 'support_contact'.
    """
    policies = _load_shop_policies()
    entry = policies.get(topic)
    if entry is None:
        return {"status": "not_found", "available_topics": list(policies.keys())}
    return {"status": "success", "topic": topic, **entry}
