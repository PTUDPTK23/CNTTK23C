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
        Description: "Day trang thai luot nop ve may khach theo thoi gian thuc.",
        DueDate: new DateOnly(2026, 4, 1), IsOpen: true,
        Submissions: [ new Submission("SV001", "processing") ]),
    new(Id: 3, Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi /graphql cho danh sach bai tap.",
        DueDate: new DateOnly(2026, 4, 20), IsOpen: false,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new {
    service = "EduSubmitGraphqlApi", graphqlEndpoint = "/graphql" }));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

record Assignment(int Id, string Title, string Description,
                  DateOnly DueDate, bool IsOpen, List<Submission> Submissions);
record Submission(string StudentCode, string Status);
record GraphqlRequest(string Query);