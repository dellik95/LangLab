---
name: add-background-job
description: "Adds a scheduled .NET BackgroundService or recurring worker with scoped dependencies, cancellation and retry handling. Фонові завдання LangLab."
---

# Add a background job

Establish the schedule, time zone, first-run policy, overlap behavior and recovery after downtime. Check the existing scheduler, host registration and deployment replica count before choosing a timer or durable queue.

- For an in-process interval job, register a hosted service once in the owning host. Use a cancellable `PeriodicTimer` for repeated ticks. Decide whether the first run happens immediately or after one interval.
- Resolve handlers and database contexts in a new async scope per iteration using `IServiceScopeFactory.CreateAsyncScope()`. Await completion before disposal. Pass the stopping token through each call. Treat requested shutdown as normal completion.
- Delegate business work to the owning use case. Bound batches and distinguish a retryable failure from a permanent one. Use an idempotency key, lease or transactional claim if two replicas or a restart could repeat a side effect.
- Log the result, duration and next attempt without sensitive payloads. Verify host startup, success, failure recovery, cancellation and duplicate execution using a controllable clock or explicit single-run method.
