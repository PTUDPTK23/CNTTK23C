using System.Text.Json.Serialization;

sealed class SimpleGraphqlExecutor
{
    private readonly IReadOnlyList<Assignment> assignments;

    public SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
    {
        this.assignments = assignments;
    }

    public GraphqlResponse Execute(string? query)
    {
        return GraphqlResponse.FromError("Bo thuc thi GraphQL dang duoc khoi tao.");
    }
}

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
