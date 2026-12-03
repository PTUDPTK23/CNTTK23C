using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5000");

var assignments = new List<Assignment>
{
    new(
        1,
        "Bai tap REST API",
        "Xay dung REST API co cac thao tac co ban.",
        new DateOnly(2026, 3, 15),
        true,
        10,
        [new Submission("SV001", "received"), new Submission("SV002", "graded")]),
    new(
        2,
        "Bai tap SignalR",
        "Xay dung ung dung giao tiep thoi gian thuc bang SignalR.",
        new DateOnly(2026, 4, 15),
        true,
        10,
        [new Submission("SV001", "processing")]),
    new(
        3,
        "Bai tap GraphQL",
        "Xay dung API GraphQL va truy van du lieu.",
        new DateOnly(2026, 5, 15),
        false,
        10,
        [])
};

var executor = new SimpleGraphqlExecutor(assignments);
var app = builder.Build();

app.MapGet("/", () => Results.Ok(new { service = "SubmissionGraphqlApi", graphqlEndpoint = "/graphql" }));
app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

record Submission(string StudentCode, string Status);

record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<Submission> Submissions);

record GraphqlRequest(string? Query);

sealed record GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);

    public static GraphqlResponse FromError(string error) => new(null, [error]);
}
