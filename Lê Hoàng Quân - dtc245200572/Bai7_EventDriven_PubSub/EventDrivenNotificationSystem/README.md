# EduSubmit Notification System

## Build and run

Run `dotnet build` from this directory. Start RabbitMQ locally on port `5672`
with the `guest` / `guest` credentials, then open four terminals in this order:

1. `dotnet run --project src\Submission.Api`
2. `dotnet run --project src\Notification.Api`
3. `dotnet run --project src\Grading.Worker`
4. `dotnet run --project src\Submission.RealtimeClient`

Submission.Api listens on `http://localhost:5200`, and Notification.Api listens
on `http://localhost:5300`. The first submission ID in each fresh Submission.Api
process is `57201`. Its GET endpoint continues to report `Processing`; the
notification endpoint reports the graded result.

Use [requests.http](requests.http) for the eight REST checks. For the valid
submission case, copy the returned SubmissionId into `@submissionId` before
running checks 4 and 5.

## PT2 — durable notification queue

1. Start the system, then stop Notification.Api with Ctrl+C.
2. Submit two assignments with RealtimeClient or requests.http.
3. Confirm Grading.Worker publishes both events.
4. In the RabbitMQ management UI, check that
   `edusubmit.notifications.submission-graded` still exists with Ready `2` and
   Consumers `0`.
5. Restart Notification.Api and verify both queued events are consumed.

Do not delete the queue, purge messages, or remove RabbitMQ data.

## PT3 — mismatched routing key experiment

Temporarily change the worker publish argument in
`src\Grading.Worker\GradingWorker.cs` from
`MessagingNames.SubmissionGradedRoutingKey` to the literal
`"submission.grade"`. Rebuild and restart Grading.Worker, then submit an
assignment. The worker grades and publishes, but Notification.Api does not
receive the event; RealtimeClient times out after 15 seconds. Restore
`MessagingNames.SubmissionGradedRoutingKey` and rebuild before normal use.
The checked-in code uses the correct routing key.

## PT4 — optional RabbitMQ-unavailable check

Stop RabbitMQ and start Notification.Api. RabbitMqGradedEventSubscriber reports
the connection failure; by the default .NET BackgroundService exception
behavior, the host may stop, including the API. Submission.Api also depends on
RabbitMQ when starting. Restart RabbitMQ before resuming the main tests. Do not
change the final RabbitMQ settings or remove its data.
