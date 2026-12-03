var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(Id: 1, Title: "Bai tap REST API",
        Description: "Xay dung API quan ly bai tap va luot nop.",
        DueDate: new DateOnly(2026, 3, 15), IsOpen: true,
        Submissions: [ new Submission("SV001", "received"),
                       new Submission("SV002", "graded") ]),
    new(Id: 2, Title: "Bai tap SignalR",
        Description: "Day trang thai luot nop theo thoi gian thuc.",
        DueDate: new DateOnly(2026, 3, 29), IsOpen: true,
        Submissions: [ new Submission("SV001", "processing") ]),
    new(Id: 3, Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi GraphQL cho danh sach bai tap.",
        DueDate: new DateOnly(2026, 4, 12), IsOpen: false,
        Submissions: [])
};

// Executor tạo một lần, dùng lại cho mọi yêu cầu
var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new {
    service = "EduSubmitGraphqlApi", graphqlEndpoint = "/graphql" }));

// REST để so sánh byte ở bước 7 (trả đủ mọi trường)
app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

record GraphqlRequest(string? Query);
record Assignment(int Id, string Title, string Description,
                  DateOnly DueDate, bool IsOpen, List<Submission> Submissions);
record Submission(string StudentCode, string Status);
