using System.Text.Json.Serialization;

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
        Submissions:
        [
            new Submission("SV001", "received"),
            new Submission("SV002", "graded")
        ],
        MaxPoints: 10),
    new(
        Id: 2,
        Title: "Bai tap SignalR",
        Description: "Xay dung hub theo doi trang thai cham bai.",
        DueDate: new DateOnly(2026, 3, 22),
        IsOpen: true,
        Submissions:
        [
            new Submission("SV001", "processing")
        ],
        MaxPoints: 10),
    new(
        Id: 3,
        Title: "Bai tap GraphQL",
        Description: "Xay dung diem cuoi /graphql cho he thong.",
        DueDate: new DateOnly(2026, 3, 1),
        IsOpen: false,
        Submissions: [],
        MaxPoints: 10)
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmitGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run("http://localhost:5000");

record Submission(string StudentCode, string Status);

record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    List<Submission> Submissions,
    int MaxPoints);

record GraphqlRequest(string Query);

sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data)
        => new(data, null);

    public static GraphqlResponse FromError(string message)
        => new(null, [message]);
}