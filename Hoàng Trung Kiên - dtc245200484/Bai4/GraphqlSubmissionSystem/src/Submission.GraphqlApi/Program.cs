
var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

var assignments = new List<Assignment>
{
    new(
        Id: 1,
        Title: "Bai tap REST API",
        Description: "Xay dung API quan ly bai tap va luot nop.",
        DueDate: new DateOnly(2026, 3, 15),
        IsOpen: true,
        Submissions:
        [
            new Submission("SV001", "received"),
            new Submission("SV002", "graded")
        ]),

    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Xay dung ung dung thong bao thoi gian thuc.",
        DueDate: new DateOnly(2026, 3, 20),
        IsOpen: true,
        Submissions:
        [
            new Submission("SV001", "processing")
        ]),

    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Xay dung GraphQL API cho he thong EduSubmit.",
        DueDate: new DateOnly(2026, 3, 25),
        IsOpen: false,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => "EduSubmit GraphQL API is running.");

app.MapGet("/api/assignments", () => assignments);

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);

    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run("http://localhost:5000");

public record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    List<Submission> Submissions);

public record Submission(string StudentCode, string Status);

public record GraphqlRequest(string? Query);
