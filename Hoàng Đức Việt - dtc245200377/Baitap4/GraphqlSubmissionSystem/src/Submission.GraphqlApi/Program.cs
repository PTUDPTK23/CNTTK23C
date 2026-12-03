var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

List<Assignment> assignments =
[
    new(
        Id: 1,
        Title: "Bai tap REST API",
        Description: "Thiet ke RESTful API voi ASP.NET Core Minimal API cho he thong nop bai EduSubmit",
        DueDate: new DateOnly(2026, 12, 10),
        IsOpen: true,
        MaxPoints: 100,
        Submissions:
        [
            new("DTC245200377", "graded"),
            new("DTC245200102", "processing"),
            new("DTC245200215", "received")
        ]),
    new(
        Id: 2,
        Title: "Bai tap GraphQL",
        Description: "Xay dung GraphQL endpoint tuy chon truong du lieu va toi uu payload cho EduSubmit",
        DueDate: new DateOnly(2026, 12, 17),
        IsOpen: true,
        MaxPoints: 100,
        Submissions:
        [
            new("DTC245200377", "received"),
            new("DTC245200188", "graded")
        ]),
    new(
        Id: 3,
        Title: "Bai tap SignalR Realtime",
        Description: "Thiet ke Hub theo doi trang thai cham bai thoi gian thuc (da het han nop)",
        DueDate: new DateOnly(2026, 11, 25),
        IsOpen: false,
        MaxPoints: 50,
        Submissions:
        [
            new("DTC245200377", "graded"),
            new("DTC245200102", "graded"),
            new("DTC245200188", "failed"),
            new("DTC245200215", "graded")
        ])
];

app.MapGet("/", () => Results.Ok(new
{
    service = "SubmissionGraphqlApi",
    status = "running",
    restEndpoint = "/api/assignments",
    graphqlEndpoint = "/graphql"
}));

app.MapGet("/api/assignments", () => Results.Ok(assignments));

// Khoi tao SimpleGraphqlExecutor 1 lan duy nhat de tai su dung cho moi request
var graphqlExecutor = new SimpleGraphqlExecutor(assignments);

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var result = graphqlExecutor.Execute(request.Query);
    return result.HasErrors
        ? Results.BadRequest(result)
        : Results.Ok(result);
});

app.Run();

record Submission(string StudentCode, string Status);

record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<Submission> Submissions);
