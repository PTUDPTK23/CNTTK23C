using EduSubmit.GraphqlApi;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Dữ liệu mẫu lưu trong bộ nhớ (bổ sung Description/DueDate cho bài 2–3 và MaxPoints cho BT1).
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
        ],
        MaxPoints: 10
    ),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Xay dung ung dung realtime day trang thai luot nop.",
        DueDate: new DateOnly(2026, 3, 22),
        IsOpen: true,
        Submissions:
        [
            new Submission("SV001", "processing")
        ],
        MaxPoints: 10
    ),
    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi /graphql chon truong dong cho EduSubmit.",
        DueDate: new DateOnly(2026, 3, 29),
        IsOpen: false,
        Submissions: [],
        MaxPoints: 10
    )
};

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmitGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

// Điểm cuối REST trả về đầy đủ 7 thuộc tính để đối chiếu với GraphQL.
app.MapGet("/api/assignments", () => Results.Ok(assignments));

// Tạo executor một lần và tái sử dụng cho mọi yêu cầu POST /graphql.
var executor = new SimpleGraphqlExecutor(assignments);

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

/// <summary>
/// Đại diện cho một lượt nộp bài của sinh viên trong bộ nhớ.
/// </summary>
public record Submission(
    string StudentCode,
    string Status
);

/// <summary>
/// Đại diện cho một bài tập trong hệ thống EduSubmit (gồm MaxPoints cho BT1).
/// </summary>
public record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    List<Submission> Submissions,
    int MaxPoints
);
