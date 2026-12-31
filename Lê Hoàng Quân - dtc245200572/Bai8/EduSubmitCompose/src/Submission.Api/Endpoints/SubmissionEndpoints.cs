using Microsoft.AspNetCore.Http.HttpResults;
using Submission.Api.Services;

namespace Submission.Api.Endpoints;

public static class SubmissionEndpoints
{
    public static void MapSubmissionEndpoints(this WebApplication app)
    {
        app.MapPost("/api/submissions", async Task<IResult> (
                CreateSubmissionRequest request,
                ISubmissionService submissions,
                CancellationToken cancellationToken) =>
            {
                try
                {
                    var submissionId = await submissions.CreateAsync(request, cancellationToken);
                    var submission = await submissions.GetByIdAsync(submissionId, cancellationToken)
                        ?? throw new InvalidOperationException("Created submission was not stored.");
                    return TypedResults.Accepted($"/api/submissions/{submissionId}", submission);
                }
                catch (GradingJobPublishException exception)
                {
                    // BT3 (Phan 5): tra 503 kem ly do ro rang, bai nop duoc danh dau Failed
                    return TypedResults.Problem(
                        title: "Khong gui duoc job cham bai – RabbitMQ chua san sang",
                        detail: exception.Message,
                        statusCode: StatusCodes.Status503ServiceUnavailable,
                        extensions: new Dictionary<string, object?>
                        {
                            ["submissionId"] = exception.SubmissionId,
                            ["submissionStatus"] = "Failed"
                        });
                }
            })
            .WithName("CreateSubmission")
            .WithSummary("Submit an assignment for grading")
            .WithDescription("Creates a grading job and returns its current Processing state. Returns 503 with the submission marked Failed when the grading job cannot be published.")
            .Produces<SubmissionResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesValidationProblem();

        app.MapGet("/api/submissions/{submissionId:int}",
                async Task<Results<Ok<SubmissionResponse>, NotFound>> (
                    int submissionId,
                    ISubmissionService submissions,
                    CancellationToken cancellationToken) =>
                {
                    var submission = await submissions.GetByIdAsync(submissionId, cancellationToken);
                    return submission is null
                        ? TypedResults.NotFound()
                        : TypedResults.Ok(submission);
                })
            .WithName("GetSubmission")
            .WithSummary("Get submission state")
            .WithDescription("Returns the submission state: Processing, or Failed when the grading job could not be published.")
            .Produces<SubmissionResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }
}
