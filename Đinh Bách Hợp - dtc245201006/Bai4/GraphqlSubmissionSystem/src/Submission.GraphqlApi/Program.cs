using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(Id: 1, Title: "Bai tap REST API",
        Description: "Xay dung API quan ly bai tap va luot nop.",
        DueDate: new DateOnly(2026, 3, 15), IsOpen: true, MaxPoints: 10,
        Submissions: [ new Submission("SV001", "received"),
                       new Submission("SV002", "graded") ]),
    new(Id: 2, Title: "Bai tap SignalR",
        Description: "Day trang thai cham bai ve may khach bang SignalR.",
        DueDate: new DateOnly(2026, 4, 1), IsOpen: true, MaxPoints: 10,
        Submissions: [ new Submission("SV001", "processing") ]),
    new(Id: 3, Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi GraphQL cho danh sach bai tap.",
        DueDate: new DateOnly(2026, 5, 1), IsOpen: false, MaxPoints: 10,
        Submissions: [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmitGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

// REST de so sanh o buoc 7: tra du moi truong
app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

record GraphqlRequest(string Query);

record Assignment(int Id, string Title, string Description, DateOnly DueDate,
                  bool IsOpen, int MaxPoints, List<Submission> Submissions);

record Submission(string StudentCode, string Status);

sealed record GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);

    public static GraphqlResponse FromError(string message) => new(null, [message]);
}