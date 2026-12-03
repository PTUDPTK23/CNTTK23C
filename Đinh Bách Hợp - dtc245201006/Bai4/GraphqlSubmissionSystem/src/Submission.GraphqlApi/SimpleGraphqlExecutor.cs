using System.Text.Json.Serialization;

sealed class SimpleGraphqlExecutor
{
    private readonly IReadOnlyList<Assignment> _assignments;

    public SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
        => _assignments = assignments;

    public GraphqlResponse Execute(string? query)
        => GraphqlResponse.FromError("Chua cai dat.");
}

sealed record GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data)
        => new(data, null);

    public static GraphqlResponse FromError(string message)
        => new(null, [message]);
}