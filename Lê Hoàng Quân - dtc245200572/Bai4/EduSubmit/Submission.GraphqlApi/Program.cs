using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(1, "Bai tap REST API", "Xay dung REST API cho he thong quan ly.", new DateOnly(2026, 12, 10), true,
    [
        new(1, "Nguyen An", new DateOnly(2026, 12, 5), "Submitted"),
        new(2, "Tran Binh", new DateOnly(2026, 12, 6), "Submitted")
    ]),
    new(2, "Bai tap SignalR", "Xay dung ung dung giao tiep thoi gian thuc.", new DateOnly(2026, 12, 17), true,
    [
        new(3, "Le Chi", new DateOnly(2026, 12, 7), "Submitted")
    ]),
    new(3, "Bai tap GraphQL", "Xay dung API GraphQL va truy van du lieu.", new DateOnly(2026, 12, 1), false,
    [])
};

var executor = new SimpleGraphqlExecutor();

app.MapGet("/", () => new
{
    service = "Submission.GraphqlApi",
    graphqlEndpoint = "/graphql",
    restEndpoint = "/api/assignments"
});

app.MapGet("/api/assignments", () => assignments);

app.MapPost("/graphql", async (HttpRequest request) =>
{
    if (!request.HasJsonContentType())
    {
        return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
    }

    GraphqlRequest? graphqlRequest;
    try
    {
        graphqlRequest = await request.ReadFromJsonAsync<GraphqlRequest>();
    }
    catch (JsonException)
    {
        return GraphqlErrors.BadRequest("Request body must be valid JSON.");
    }

    if (graphqlRequest is null)
    {
        return GraphqlErrors.BadRequest("Request body is required.");
    }

    return executor.Execute(graphqlRequest.Query, assignments);
});

app.Run("http://localhost:5000");

public sealed record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    List<Submission> Submissions);

public sealed record Submission(int Id, string StudentName, DateOnly SubmittedAt, string Status);

public sealed record GraphqlRequest(string? Query);

internal static class GraphqlErrors
{
    public static IResult BadRequest(string message) =>
        Results.BadRequest(new { errors = new[] { new { message } } });
}
