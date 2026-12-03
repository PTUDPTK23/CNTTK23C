using System.Text.Json;

namespace Submission.GraphqlClient.DTOs;

/// <summary>
/// Thân yêu cầu gửi tới điểm cuối POST /graphql.
/// </summary>
public sealed record GraphqlRequest(string Query);

/// <summary>
/// Phản hồi GraphQL phía máy khách: Data đọc động bằng JsonElement vì hình dạng phụ thuộc từng truy vấn.
/// </summary>
public sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
