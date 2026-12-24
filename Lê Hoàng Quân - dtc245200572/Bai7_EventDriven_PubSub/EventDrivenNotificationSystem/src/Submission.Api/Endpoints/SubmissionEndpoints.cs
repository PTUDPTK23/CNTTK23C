using Microsoft.AspNetCore.Http.HttpResults;
using Submission.Api.Services;

namespace Submission.Api.Endpoints;

public static class SubmissionEndpoints
{
    public static void MapSubmissionEndpoints(this WebApplication app)
    {
        app.MapPost("/api/submissions", async Task<Accepted<SubmissionResponse>> (
                CreateSubmissionRequest request,
                ISubmissionService submissions,
                CancellationToken cancellationToken) =>
            {
                var submissionId = await submissions.CreateAsync(request, cancellationToken);
                var submission = await submissions.GetByIdAsync(submissionId, cancellationToken)
                    ?? throw new InvalidOperationException("Created submission was not stored.");
                return TypedResults.Accepted($"/api/submissions/{submissionId}", submission);
            })
            .WithName("CreateSubmission")
            .WithSummary("Submit an assignment for grading")
            .WithDescription("Creates a grading job and returns its current Processing state.")
            .Produces<SubmissionResponse>(StatusCodes.Status202Accepted)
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
            .WithDescription("Returns the submission state, which remains Processing.")
            .Produces<SubmissionResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }
}
