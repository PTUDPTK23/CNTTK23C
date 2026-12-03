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
/// Bộ thực thi GraphQL tối giản phục vụ bài tập EduSubmit GraphQL (hỗ trợ BT1 maxPoints và BT2 truy vấn lồng submissions).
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

    private static readonly string[] SupportedSubmissionFields =
    [
        "studentCode",
        "status"
    ];

    private readonly IReadOnlyList<Assignment> _assignments = assignments;

    /// <summary>
    /// Trích xuất danh sách trường phẳng trong khối assignments { ... } bằng Regex, loại bỏ trùng lặp và giữ nguyên thứ tự.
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
    /// Thực thi truy vấn GraphQL theo 3 nấc kiểm tra và định hình kết quả theo trường được yêu cầu.
    /// </summary>
    public GraphqlResponse Execute(string? query)
    {
        // Nấc 1: Kiểm tra truy vấn rỗng.
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
        }

        // Nấc 2: Phân tích bằng Regex cho truy vấn phẳng; nếu không khớp thì thử bộ phân tích đệ quy cho BT2 (truy vấn lồng).
        var requestedFields = ParseAssignmentFields(query);
        List<string>? submissionFields = null;

        if (requestedFields.Count == 0)
        {
            if (!TryParseNestedAssignmentQuery(query, out requestedFields, out submissionFields, out var parseError))
            {
                return GraphqlResponse.FromError(parseError ?? "Truy van can co dang: query { assignments { id title } }.");
            }
        }

        // Nấc 3: Đối chiếu tên trường với lược đồ thu nhỏ (phân biệt hoa/thường bằng Ordinal).
        var unsupportedFields = requestedFields
            .Where(f => submissionFields is null || !string.Equals(f, "submissions", StringComparison.Ordinal))
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();

        if (unsupportedFields.Length > 0)
        {
            return GraphqlResponse.FromError($"Truong khong ho tro: {string.Join(", ", unsupportedFields)}.");
        }

        // Nấc 4: Gọi resolver định hình từng Assignment theo đúng tập trường máy khách chọn.
        var shaped = _assignments
            .Select(a => ShapeAssignment(a, requestedFields, submissionFields))
            .ToArray();

        return GraphqlResponse.FromData(new Dictionary<string, object?>
        {
            ["assignments"] = shaped
        });
    }

    private static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment,
        IReadOnlyList<string> requestedFields,
        IReadOnlyList<string>? submissionFields = null)
    {
        var shaped = new Dictionary<string, object?>();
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
                "submissions" when submissionFields is not null =>
                    assignment.Submissions.Select(s => ShapeSubmission(s, submissionFields)).ToArray(),
                _ => null
            };
        }

        return shaped;
    }

    private static Dictionary<string, object?> ShapeSubmission(
        Submission submission,
        IReadOnlyList<string> requestedFields)
    {
        var shaped = new Dictionary<string, object?>();
        foreach (var field in requestedFields)
        {
            shaped[field] = field switch
            {
                "studentCode" => submission.StudentCode,
                "status" => submission.Status,
                _ => null
            };
        }

        return shaped;
    }

    /// <summary>
    /// Bộ phân tích đệ quy tối giản cho BT2: hỗ trợ truy vấn lồng dạng assignments { title submissions { studentCode status } }.
    /// </summary>
    private static bool TryParseNestedAssignmentQuery(
        string query,
        out List<string> assignmentFields,
        out List<string>? submissionFields,
        out string? errorMessage)
    {
        assignmentFields = [];
        submissionFields = null;
        errorMessage = null;

        var match = Regex.Match(query, @"\bassignments\s*\{", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return false;
        }

        var index = match.Index + match.Length - 1; // Trỏ vào dấu '{' mở đầu của khối assignments.
        var tokens = Tokenize(query[index..]);
        if (tokens.Count == 0)
        {
            return false;
        }

        var cursor = 0;
        if (!ParseSelectionSet(tokens, ref cursor, out var parsedEntries))
        {
            return false;
        }

        var seenAssignmentFields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, children) in parsedEntries)
        {
            if (children is not null)
            {
                if (!string.Equals(name, "submissions", StringComparison.Ordinal))
                {
                    errorMessage = $"Truong khong ho tro: {name}.";
                    return false;
                }

                if (children.Count == 0)
                {
                    return false;
                }

                var subList = new List<string>();
                var seenSubFields = new HashSet<string>(StringComparer.Ordinal);
                foreach (var (childName, grandChildren) in children)
                {
                    if (grandChildren is not null)
                    {
                        errorMessage = $"Truong khong ho tro: {childName}.";
                        return false;
                    }

                    if (seenSubFields.Add(childName))
                    {
                        subList.Add(childName);
                    }
                }

                var unsupportedSub = subList
                    .Except(SupportedSubmissionFields, StringComparer.Ordinal)
                    .ToArray();
                if (unsupportedSub.Length > 0)
                {
                    errorMessage = $"Truong khong ho tro: {string.Join(", ", unsupportedSub)}.";
                    return false;
                }

                submissionFields = subList;
            }

            if (seenAssignmentFields.Add(name))
            {
                assignmentFields.Add(name);
            }
        }

        return assignmentFields.Count > 0;
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c) || c == ',')
            {
                i++;
                continue;
            }

            if (c is '{' or '}')
            {
                tokens.Add(c.ToString());
                i++;
                continue;
            }

            if (char.IsLetter(c))
            {
                var start = i;
                while (i < text.Length && char.IsLetterOrDigit(text[i]))
                {
                    i++;
                }

                tokens.Add(text[start..i]);
                continue;
            }

            // Gặp ký tự không thuộc truy vấn chọn trường hợp lệ (vd: dấu '(', ':').
            return [];
        }

        return tokens;
    }

    private static bool ParseSelectionSet(
        IReadOnlyList<string> tokens,
        ref int cursor,
        out List<(string Name, List<(string Name, List<(string Name, object?)>?)>? Children)> entries)
    {
        entries = [];
        if (cursor >= tokens.Count || tokens[cursor] != "{")
        {
            return false;
        }

        cursor++; // Bỏ qua '{'.
        while (cursor < tokens.Count && tokens[cursor] != "}")
        {
            var name = tokens[cursor];
            if (name is "{" or "}")
            {
                return false;
            }

            cursor++;
            if (cursor < tokens.Count && tokens[cursor] == "{")
            {
                if (!ParseFlatChildren(tokens, ref cursor, out var childEntries))
                {
                    return false;
                }

                entries.Add((name, childEntries));
            }
            else
            {
                entries.Add((name, null));
            }
        }

        if (cursor >= tokens.Count || tokens[cursor] != "}")
        {
            return false;
        }

        cursor++; // Bỏ qua '}'.
        return true;
    }

    private static bool ParseFlatChildren(
        IReadOnlyList<string> tokens,
        ref int cursor,
        out List<(string Name, List<(string Name, object?)>? Children)> children)
    {
        children = [];
        if (cursor >= tokens.Count || tokens[cursor] != "{")
        {
            return false;
        }

        cursor++;
        while (cursor < tokens.Count && tokens[cursor] != "}")
        {
            var name = tokens[cursor];
            if (name is "{" or "}")
            {
                return false;
            }

            cursor++;
            if (cursor < tokens.Count && tokens[cursor] == "{")
            {
                // Đánh dấu có lồng sâu hơn 2 cấp để trả về thông báo lỗi phù hợp.
                children.Add((name, []));
                return false;
            }

            children.Add((name, null));
        }

        if (cursor >= tokens.Count || tokens[cursor] != "}")
        {
            return false;
        }

        cursor++;
        return true;
    }
}
