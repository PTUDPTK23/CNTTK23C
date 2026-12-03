using System.Text.Json.Serialization;

namespace EduSubmit.GraphqlApi;

/// <summary>
/// DTO đầu vào nhận truy vấn GraphQL từ phần thân JSON của POST /graphql.
/// </summary>
public sealed record GraphqlRequest(string? Query);

/// <summary>
/// Chuẩn phản hồi GraphQL chứa data khi thành công hoặc errors khi thất bại.
/// </summary>
public sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    string[]? Errors
)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);

    public static GraphqlResponse FromError(string message) => new(null, [message]);
}

/// <summary>
/// Bộ thực thi GraphQL tối giản phục vụ bài tập EduSubmit GraphQL.
/// </summary>
public sealed class SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
{
    private readonly IReadOnlyList<Assignment> _assignments = assignments;

    public GraphqlResponse Execute(string? query)
    {
        _ = _assignments;
        return GraphqlResponse.FromError("Chua trien khai Execute.");
    }
}
