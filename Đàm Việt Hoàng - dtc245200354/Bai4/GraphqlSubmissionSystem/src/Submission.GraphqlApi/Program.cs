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
            new("SV001", "received"),
            new("SV002", "graded")
        ]),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Xay dung kenh theo doi trang thai nop bai thoi gian thuc.",
        DueDate: new DateOnly(2026, 3, 22),
        IsOpen: true,
        MaxPoints: 15,
        Submissions:
        [
            new("SV001", "processing")
        ]),
    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Viet truy van chon truong cho danh sach bai tap.",
        DueDate: new DateOnly(2026, 3, 29),
        IsOpen: false,
        MaxPoints: 20,
        Submissions: [])
};

var simpleExecutor = new SimpleGraphqlExecutor(assignments);
var schemaExecutor = new EduSchema(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.GraphqlApi",
    graphqlEndpoint = "/graphql",
    simpleRegexEndpoint = "/graphql/simple",
    schemaEndpoint = "/graphql/schema",
    restEndpoint = "/api/assignments"
}));

app.MapGet("/graphql/schema", () => Results.Text(EduSchema.SchemaSdl, "text/plain; charset=utf-8"));

app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = schemaExecutor.Execute(request);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.MapPost("/graphql/simple", (GraphqlRequest request) =>
{
    var response = simpleExecutor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();
