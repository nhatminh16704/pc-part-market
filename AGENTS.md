# Project Instructions

## Git Workflow
- **Commit after every completed step/task.** Do not bundle multiple separate tasks or steps into a single commit.
- Stage only the files modified for that specific step; leave unrelated or pre-existing working-tree changes untouched.

## Event & Consumer Naming Conventions
- **Domain Events** (internal MediatR events in `Ordering.Domain`): keep the `DomainEvent` suffix (e.g., `OrderCancelledDomainEvent`, `OrderStatusChangedToPaidDomainEvent`).
- **Integration Events** (cross-service MassTransit/RabbitMQ contracts in `src/Contracts/`): use the concise `*Event` suffix—do not use `IntegrationEvent` or `StatusChangedTo` (e.g., `OrderCreatedEvent`, `OrderPaidEvent`, `ClearBasketEvent`).
- **MassTransit Consumers**: name consumers with the `*Consumer` suffix describing the action or event (e.g., `ReserveStockConsumer`, `CommitStockConsumer`, `ClearBasketConsumer`).
