using EduSubmit.Api;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(1, "REST API", "Xây dựng API đầu tiên"),
    new(2, "GraphQL", "Truy vấn dữ liệu bằng GraphQL"),
    new(3, "Client", "Gọi API bằng HttpClient")
};
var submissions = new List<Submission>();
var graphql = new SimpleGraphqlExecutor(assignments, Submit);

app.MapGet("/", () => Results.Ok(new { service = "EduSubmit.Api", status = "running" }));
app.MapGet("/api/assignments", () => Results.Ok(assignments));
app.MapGet("/api/assignments/{id:int}", (int id) => assignments.FirstOrDefault(a => a.Id == id) is { } item ? Results.Ok(item) : Results.NotFound());
app.MapPost("/api/submissions", (CreateSubmissionRequest request) =>
    Submit(request) is { } item ? Results.Created($"/api/submissions/{item.Id}", item) : Results.BadRequest(new { message = "Dữ liệu không hợp lệ" }));
app.MapGet("/api/submissions/{id:guid}", (Guid id) => submissions.FirstOrDefault(s => s.Id == id) is { } item ? Results.Ok(item) : Results.NotFound());
app.MapPost("/graphql", (GraphQlRequest request) => Results.Ok(graphql.Execute(request)));

app.Run();

Submission? Submit(CreateSubmissionRequest request)
{
    if (request.AssignmentId <= 0 || string.IsNullOrWhiteSpace(request.StudentCode) || string.IsNullOrWhiteSpace(request.RepositoryUrl)) return null;
    var item = new Submission(Guid.NewGuid(), request.AssignmentId, request.StudentCode.Trim(), request.RepositoryUrl.Trim(), "received", DateTimeOffset.UtcNow);
    submissions.Add(item);
    return item;
}
