# Project Instructions

## Git Workflow
- **Commit after every completed step/task.** Do not bundle multiple separate tasks or steps into a single commit.
- Stage only the files modified for that specific step; leave unrelated or pre-existing working-tree changes untouched.

## Service-to-Service Communication
- **Use gRPC for synchronous inter-service communication.** When one backend microservice needs to query or call another microservice synchronously, use gRPC (`.proto` contracts + `AddGrpcClient`) instead of REST/HTTP.

