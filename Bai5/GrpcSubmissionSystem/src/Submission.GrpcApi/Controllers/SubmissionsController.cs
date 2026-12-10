using Grpc.Core;
using Microsoft.AspNetCore.Mvc;

namespace Submission.GrpcApi.Controllers;

[ApiController]
[Route("api/submissions")]
public class SubmissionsController : ControllerBase
{
    private readonly GradingService.GradingServiceClient _gradingClient;
    private readonly ILogger<SubmissionsController> _logger;

    public SubmissionsController(
        GradingService.GradingServiceClient gradingClient,
        ILogger<SubmissionsController> logger)
    {
        _gradingClient = gradingClient;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> CreateSubmission(
        [FromBody] CreateSubmissionDto request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest(new { message = "Request body is required." });
        }

        if (request.AnswerText is null)
        {
            return BadRequest(new { message = "answerText is required." });
        }

        try
        {
            var grpcRequest = new GradeSubmissionRequest
            {
                SubmissionId = request.SubmissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId ?? string.Empty,
                AnswerText = request.AnswerText
            };

            var deadline = DateTime.UtcNow.AddSeconds(5);
            var response = await _gradingClient.GradeSubmissionAsync(
                grpcRequest,
                deadline: deadline,
                cancellationToken: cancellationToken);

            return Ok(new
            {
                submissionId = response.SubmissionId,
                score = response.Score,
                feedback = response.Feedback,
                grader = response.Grader
            });
        }
        catch (RpcException ex) when (ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded)
        {
            _logger.LogWarning(ex, "Grading service error: {StatusCode}", ex.StatusCode);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Grading service is unavailable.",
                statusCode = ex.StatusCode.ToString(),
                detail = ex.Status.Detail
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "HTTP connection error calling grading service.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Cannot connect to grading service."
            });
        }
    }

    [HttpGet("{studentId}/history")]
    public async Task<IActionResult> GetHistory(
        string studentId,
        CancellationToken cancellationToken)
    {
        try
        {
            var grpcRequest = new GetSubmissionHistoryRequest
            {
                StudentId = studentId
            };

            var deadline = DateTime.UtcNow.AddSeconds(5);
            var response = await _gradingClient.GetSubmissionHistoryAsync(
                grpcRequest,
                deadline: deadline,
                cancellationToken: cancellationToken);

            return Ok(response);
        }
        catch (RpcException ex) when (ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded)
        {
            _logger.LogWarning(ex, "Grading service error getting history: {StatusCode}", ex.StatusCode);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Grading service is unavailable.",
                statusCode = ex.StatusCode.ToString(),
                detail = ex.Status.Detail
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "HTTP connection error getting history.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Cannot connect to grading service."
            });
        }
    }
}

public record CreateSubmissionDto(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string? AnswerText);