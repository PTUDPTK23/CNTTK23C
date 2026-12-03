var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Bước 2: dữ liệu mẫu trong bộ nhớ (3 bài tập). BT1: thêm maxPoints.
var assignments = new List<Assignment>
{
    new(Id: 1, Title: "Bai tap REST API",
        Description: "Xay dung API quan ly bai tap va luot nop.",
        DueDate: new DateOnly(2026, 3, 15), IsOpen: true, MaxPoints: 10,
        Submissions: [ new Submission("SV001", "received"),
                       new Submission("SV002", "graded") ]),
    new(Id: 2, Title: "Bai tap SignalR",
        Description: "Day trang thai cham bai theo thoi gian thuc.",
        DueDate: new DateOnly(2026, 4, 1), IsOpen: true, MaxPoints: 10,
        Submissions: [ new Submission("SV001", "processing") ]),
    new(Id: 3, Title: "Bai tap GraphQL",
        Description: "Dung diem cuoi /graphql cho danh sach bai tap.",
        DueDate: new DateOnly(2026, 4, 20), IsOpen: false, MaxPoints: 15,
        Submissions: [])
};

// Bước 3: executor tạo một lần, dùng lại cho mọi yêu cầu
var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit GraphQL API",
    graphql = "POST /graphql",
    rest = "GET /api/assignments",
    example = "{ \"query\": \"query { assignments { id title } }\" }"
}));

// Điểm vào GraphQL duy nhất; chỉ ánh xạ POST (GET -> 405)
app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors ? Results.BadRequest(response)
                              : Results.Ok(response);
});

// Thêm để so sánh: REST trả ĐỦ mọi trường (over-fetching)
app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.Run();

record Assignment(int Id, string Title, string Description,
    DateOnly DueDate, bool IsOpen, int MaxPoints,
    List<Submission> Submissions);

record Submission(string StudentCode, string Status);

record GraphqlRequest(string? Query);
