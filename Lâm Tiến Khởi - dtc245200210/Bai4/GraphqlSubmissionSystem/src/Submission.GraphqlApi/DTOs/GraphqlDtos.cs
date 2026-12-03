using System.Text.Json.Serialization;

namespace Submission.GraphqlApi.DTOs;

/// <summary>
/// Hợp đồng thân yêu cầu GraphQL gửi lên POST /graphql.
/// </summary>
public sealed record GraphqlRequest(string? Query);

/// <summary>
/// Hợp đồng phản hồi chuẩn hóa của EduSubmit GraphQL (data hoặc errors).
/// </summary>
public sealed record GraphqlResponse(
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
