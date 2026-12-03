using Submission.GraphqlApi;
using Submission.GraphqlApi.DTOs;
using Submission.GraphqlApi.Models;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Bắt lỗi JSON sai định dạng (HTTP 400) và thiếu/sai Content-Type (HTTP 415) để không crash máy chủ.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status400BadRequest)
    {
        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(
                GraphqlResponse.FromError("Du lieu JSON khong hop le."));
        }
    }
    catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status415UnsupportedMediaType)
    {
        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
            await context.Response.WriteAsJsonAsync(
                GraphqlResponse.FromError("Thieu hoac sai header Content-Type: application/json."));
        }
    }
});

// Dữ liệu mẫu lưu trong bộ nhớ (List<Assignment>), không sử dụng CSDL.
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
            new("SV001", "received"),
            new("SV002", "graded")
        ]),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Thong bao trang thai cham bai theo thoi gian thuc.",
        DueDate: new DateOnly(2026, 3, 22),
        IsOpen: true,
        MaxPoints: 10,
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
        MaxPoints: 15,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "GraphqlSubmissionSystem",
    graphqlEndpoint = "/graphql",
    restEndpoint = "/api/assignments"
}));

// REST API trả về toàn bộ thông tin bài tập và danh sách lượt nộp để so sánh với GraphQL.
app.MapGet("/api/assignments", () => Results.Ok(assignments));

// Điểm cuối GraphQL duy nhất nhận mọi truy vấn dạng POST /graphql.
app.MapPost("/graphql", (GraphqlRequest? request) =>
{
    var response = executor.Execute(request?.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();
