using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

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
    private static readonly string[] SupportedAssignmentFields =
    [
        "id",
        "title",
        "description",
        "dueDate",
        "isOpen",
        "submissionCount",
        "maxPoints"
    ];

    private readonly IReadOnlyList<Assignment> _assignments = assignments;

    /// <summary>
    /// Trích xuất danh sách trường trong khối assignments { ... } bằng Regex, loại bỏ trùng lặp và giữ nguyên thứ tự.
    /// </summary>
    public static List<string> ParseAssignmentFields(string query)
    {
        var normalized = Regex.Replace(query, @"\s+", " ");
        var match = Regex.Match(
            normalized,
            @"assignments\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
            RegexOptions.IgnoreCase);

        if (!match.Success)
        {
            return [];
        }

        return match.Groups["fields"].Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Thực thi truy vấn GraphQL theo 3 nấc kiểm tra trước khi định hình dữ liệu trả về.
    /// </summary>
    public GraphqlResponse Execute(string? query)
    {
        // Nấc 1: Kiểm tra truy vấn rỗng.
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
        }

        // Nấc 2: Kiểm tra cấu trúc assignments { ... }.
        var requestedFields = ParseAssignmentFields(query);
        if (requestedFields.Count == 0)
        {
            return GraphqlResponse.FromError("Truy van can co dang: query { assignments { id title } }.");
        }

        // Nấc 3: Đối chiếu tên trường theo lược đồ thu nhỏ (phân biệt hoa/thường bằng Ordinal).
        var unsupportedFields = requestedFields
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();

        if (unsupportedFields.Length > 0)
        {
            return GraphqlResponse.FromError($"Truong khong ho tro: {string.Join(", ", unsupportedFields)}.");
        }

        // Nấc 4 (tạm thời trước bước B5): trả danh sách rỗng để kiểm chứng 3 nấc kiểm tra.
        _ = _assignments;
        return GraphqlResponse.FromData(new Dictionary<string, object?>
        {
            ["assignments"] = Array.Empty<Dictionary<string, object?>>()
        });
    }
}
