var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Dữ liệu mẫu trong bộ nhớ (3 bài tập, có MaxPoints cho BT1)
var assignments = new List<Assignment>
{
    new(
        Id: 1,
        Title: "Bai tap REST API",
        Description: "Xay dung API quan ly bai tap va luot nop.",
        DueDate: new DateOnly(2026, 3, 15),
        IsOpen: true,
        MaxPoints: 100,
        Submissions:
        [
            new Submission("SV001", "received"),
            new Submission("SV002", "graded")
        ]),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Them thong bao trang thai thoi gian thuc bang SignalR.",
        DueDate: new DateOnly(2026, 3, 22),
        IsOpen: true,
        MaxPoints: 100,
        Submissions:
        [
            new Submission("SV001", "processing")
        ]),
    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Cung cap diem cuoi /graphql cho danh sach bai tap.",
        DueDate: new DateOnly(2026, 3, 29),
        IsOpen: false,
        MaxPoints: 100,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.GraphqlApi",
    status = "running",
    graphqlEndpoint = "/graphql"
}));

// Điểm cuối REST giữ lại để so sánh kích thước phản hồi với GraphQL
app.MapGet("/api/assignments", () => Results.Ok(assignments));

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
    List<Submission> Submissions);

record Submission(string StudentCode, string Status);

record GraphqlRequest(string? Query);
