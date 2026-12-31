using Submission.GraphqlApi;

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
            new SubmissionItem("SV001", "received"),
            new SubmissionItem("SV002", "graded")
        ]),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Day trang thai luot nop theo thoi gian thuc bang SignalR.",
        DueDate: new DateOnly(2026, 3, 22),
        IsOpen: true,
        MaxPoints: 10,
        Submissions:
        [
            new SubmissionItem("SV001", "processing")
        ]),
    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi /graphql cho phep may khach tu chon truong.",
        DueDate: new DateOnly(2026, 3, 29),
        IsOpen: false,
        MaxPoints: 10,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "GraphqlSubmissionApi",
    graphqlEndpoint = "/graphql",
    restEndpoint = "/api/assignments"
}));

// Diem cuoi REST de so sanh kich thuoc phan hoi voi GraphQL
app.MapGet("/api/assignments", () => Results.Ok(assignments));

// Mot diem cuoi duy nhat cho moi truy van GraphQL
app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<SubmissionItem> Submissions);

record SubmissionItem(string StudentCode, string Status);

record GraphqlRequest(string? Query);
