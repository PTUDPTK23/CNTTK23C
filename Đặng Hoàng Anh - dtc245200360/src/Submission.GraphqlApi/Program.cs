// Bai4 - EduSubmit GraphQL: máy chủ (cổng 5000)
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// B2: dữ liệu mẫu trong bộ nhớ (3 bài tập)
var assignments = new List<Assignment>
{
    new(Id: 1, Title: "Bai tap REST API",
        Description: "Xay dung API quan ly bai tap va luot nop.",
        DueDate: new DateOnly(2026, 3, 15), IsOpen: true, MaxPoints: 10,
        Submissions: [ new Submission("SV001", "received"),
                       new Submission("SV002", "graded") ]),
    new(Id: 2, Title: "Bai tap SignalR",
        Description: "Day trang thai luot nop ve may khach theo thoi gian thuc.",
        DueDate: new DateOnly(2026, 3, 22), IsOpen: true, MaxPoints: 10,
        Submissions: [ new Submission("SV001", "processing") ]),
    new(Id: 3, Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi /graphql cho danh sach bai tap.",
        DueDate: new DateOnly(2026, 3, 29), IsOpen: false, MaxPoints: 20,
        Submissions: [])
};

// B3: executor tạo một lần, dùng lại cho mọi yêu cầu
var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "GraphqlSubmissionApi",
    graphqlEndpoint = "/graphql"
}));

// Chỉ để SO SÁNH: kiểu REST trả đủ mọi trường (dùng đo byte ở B7)
app.MapGet("/api/assignments", () => Results.Ok(assignments));

// Một điểm vào duy nhất cho GraphQL
app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

// B2: kiểu dữ liệu. BT1: thêm MaxPoints
record Assignment(int Id, string Title, string Description, DateOnly DueDate,
                  bool IsOpen, int MaxPoints, List<Submission> Submissions);

record Submission(string StudentCode, string Status);

// Hợp đồng thân yêu cầu: { "query": "..." }
record GraphqlRequest(string? Query);
