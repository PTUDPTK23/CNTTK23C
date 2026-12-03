using System.Text.Json.Serialization;

namespace Submission.GraphqlApi;

sealed record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<Submission> Submissions);

sealed record Submission(string StudentCode, string Status);

sealed record GraphqlRequest(string? Query);

sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);

    public static GraphqlResponse FromError(string message) => new(null, [message]);
}

sealed class SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
{
    private readonly IReadOnlyList<Assignment> _assignments = assignments;

    public GraphqlResponse Execute(string? query)
        => GraphqlResponse.FromError("SimpleGraphqlExecutor chua duoc cai dat.");
}
