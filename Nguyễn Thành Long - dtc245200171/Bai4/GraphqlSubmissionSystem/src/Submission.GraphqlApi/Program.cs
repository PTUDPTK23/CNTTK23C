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
        MaxPoints: 10,
        Submissions:
        [
            new Submission("SV001", "received"),
            new Submission("SV002", "graded")
        ]),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Xay dung tinh nang cap nhat trang thai theo thoi gian thuc.",
        DueDate: new DateOnly(2026, 4, 10),
        IsOpen: true,
        MaxPoints: 15,
        Submissions:
        [
            new Submission("SV001", "processing")
        ]),
    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Xay dung API cho phep may khach chon truong du lieu.",
        DueDate: new DateOnly(2026, 5, 1),
        IsOpen: false,
        MaxPoints: 20,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.GraphqlApi",
    graphqlEndpoint = "/graphql",
    restEndpoint = "/api/assignments"
}));

app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.MapPost("/graphql", (GraphqlRequest? request) =>
{
    var response = executor.Execute(request?.Query);
    return response.Errors is { Length: > 0 }
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

sealed record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<Submission> Submissions);

sealed record Submission(string StudentCode, string Status);
sealed record GraphqlRequest(string? Query);
sealed record GraphqlResponse(object? Data, string[]? Errors)
{
    public static GraphqlResponse FromError(string message) => new(null, [message]);
}
