var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var assignments = new List<Assignment>
{
    new(1, "Bai tap REST API", "Xay dung API quan ly bai tap va luot nop.", new DateOnly(2026, 3, 15), true, 10,
        [new("SV001", "received"), new("SV002", "graded")]),
    new(2, "Bai tap SignalR", "Theo doi trang thai luot nop bang SignalR.", new DateOnly(2026, 4, 10), true, 20,
        [new("SV001", "processing")]),
    new(3, "Bai tap GraphQL", "Xay dung diem cuoi GraphQL.", new DateOnly(2026, 5, 1), false, 15, [])
};
var executor = new SimpleGraphqlExecutor(assignments);
app.MapGet("/", () => Results.Ok(new { service = "Submission.GraphqlApi", graphqlEndpoint = "/graphql" }));
app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors ? Results.BadRequest(response) : Results.Ok(response);
});
app.Run();

public sealed record Assignment(int Id, string Title, string Description, DateOnly DueDate, bool IsOpen, int MaxPoints, List<Submission> Submissions);
public sealed record Submission(string StudentCode, string Status);
public sealed record GraphqlRequest(string? Query);
