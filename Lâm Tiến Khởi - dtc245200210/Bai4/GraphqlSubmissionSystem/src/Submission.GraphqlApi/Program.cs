using Submission.GraphqlApi.Models;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Dữ liệu mẫu lưu trong bộ nhớ (List<Assignment>), không sử dụng CSDL.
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
            new("SV001", "received"),
            new("SV002", "graded")
        ]),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Thong bao trang thai cham bai theo thoi gian thuc.",
        DueDate: new DateOnly(2026, 3, 22),
        IsOpen: true,
        Submissions:
        [
            new("SV001", "processing")
        ]),
    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi /graphql ho tro chon truong cho nhieu man hinh.",
        DueDate: new DateOnly(2026, 3, 29),
        IsOpen: false,
        Submissions: [])
};

app.MapGet("/", () => Results.Ok(new
{
    service = "GraphqlSubmissionSystem",
    graphqlEndpoint = "/graphql",
    restEndpoint = "/api/assignments"
}));

// REST API trả về toàn bộ thông tin bài tập và danh sách lượt nộp để so sánh với GraphQL.
app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.Run();
