using System.Text.RegularExpressions;
using Submission.GraphqlApi.DTOs;
using Submission.GraphqlApi.Models;

namespace Submission.GraphqlApi;

/// <summary>
/// Bộ thực thi truy vấn GraphQL tối giản cho EduSubmit: phân tích trường, kiểm tra lược đồ và định hình JSON.
/// </summary>
public sealed class SimpleGraphqlExecutor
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

    private readonly List<Assignment> _assignments;

    public SimpleGraphqlExecutor(List<Assignment> assignments)
    {
        _assignments = assignments;
    }

    /// <summary>
    /// Thực thi chuỗi truy vấn GraphQL qua các bước: kiểm tra rỗng, phân tích cú pháp, kiểm tra trường hợp lệ và định hình dữ liệu.
    /// </summary>
    public GraphqlResponse Execute(string? query)
    {
        // Nấc 1: Kiểm tra truy vấn null, rỗng hoặc chỉ gồm khoảng trắng.
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
        }

        // Nấc 2: Phân tích danh sách trường được yêu cầu trong khối assignments { ... }.
        var requestedFields = ParseAssignmentFields(query);
        if (requestedFields.Count == 0)
        {
            return GraphqlResponse.FromError(
                "Truy van can co dang: query { assignments { id title } }.");
        }

        // Nấc 3: Kiểm tra trường theo lược đồ thu nhỏ (phân biệt hoa thường bằng Ordinal).
        var unsupportedFields = requestedFields
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();

        if (unsupportedFields.Length > 0)
        {
            return GraphqlResponse.FromError(
                $"Truong khong ho tro: {string.Join(", ", unsupportedFields)}. " +
                $"Cac truong ho tro: {string.Join(", ", SupportedAssignmentFields)}.");
        }

        // Nấc 4: Định hình từng bài tập theo đúng danh sách trường máy khách yêu cầu.
        var shapedAssignments = _assignments
            .Select(assignment => ShapeAssignment(assignment, requestedFields))
            .ToArray();

        return GraphqlResponse.FromData(new Dictionary<string, object?>
        {
            ["assignments"] = shapedAssignments
        });
    }

    private static List<string> ParseAssignmentFields(string query)
    {
        var normalized = Regex.Replace(query, @"\s+", " ").Trim();
        var match = Regex.Match(
            normalized,
            @"^(?:query\s*)?\{\s*assignments\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}\s*\}$",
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
    /// Chỉ giữ lại đúng các trường được máy khách yêu cầu từ một đối tượng Assignment.
    /// </summary>
    public static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment,
        IReadOnlyList<string> requestedFields)
    {
        var shaped = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in requestedFields)
        {
            shaped[field] = field switch
            {
                "id" => assignment.Id,
                "title" => assignment.Title,
                "description" => assignment.Description,
                "dueDate" => assignment.DueDate.ToString("yyyy-MM-dd"),
                "isOpen" => assignment.IsOpen,
                "submissionCount" => assignment.Submissions.Count,
                "maxPoints" => assignment.MaxPoints,
                _ => null
            };
        }

        return shaped;
    }
}
