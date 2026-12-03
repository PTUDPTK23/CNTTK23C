using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

// Bộ thực thi GraphQL tối giản (bản học tập): nhận -> đọc trường -> kiểm tra -> phân giải -> trả về
sealed class SimpleGraphqlExecutor
{
    // "Lược đồ thu nhỏ": máy khách chỉ được hỏi trong các tên này (BT1: thêm maxPoints)
    private static readonly string[] SupportedAssignmentFields =
        ["id", "title", "description", "dueDate", "isOpen", "maxPoints", "submissionCount"];

    private readonly List<Assignment> _assignments;

    public SimpleGraphqlExecutor(List<Assignment> assignments) => _assignments = assignments;

    public GraphqlResponse Execute(string? query)
    {
        // nấc 1: rỗng?
        if (string.IsNullOrWhiteSpace(query))
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");

        // nấc 2: đúng dạng assignments { ... }?
        var requestedFields = ParseAssignmentFields(query);
        if (requestedFields.Count == 0)
            return GraphqlResponse.FromError(
                "Truy van can co dang: query { assignments { id title } }.");

        // nấc 3: trường có trong lược đồ không? (.Except = phép trừ tập hợp)
        var unsupportedFields = requestedFields
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();
        if (unsupportedFields.Length > 0)
            return GraphqlResponse.FromError(
                $"Truong khong ho tro: {string.Join(", ", unsupportedFields)}.");

        // nấc 4: thực thi resolver, chỉ giữ trường được hỏi
        var shaped = _assignments
            .Select(a => ShapeAssignment(a, requestedFields))
            .ToArray();

        return GraphqlResponse.FromData(new Dictionary<string, object?> { ["assignments"] = shaped });
    }

    // B4: Regex tìm "assignments { ... }" rồi tách tên trường
    private static List<string> ParseAssignmentFields(string query)
    {
        var normalized = Regex.Replace(query, @"\s+", " ");
        var match = Regex.Match(normalized,
            @"assignments\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return [];

        return match.Groups["fields"].Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    // B5: bộ phân giải mức đối tượng
    private static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment, IReadOnlyList<string> requestedFields)
    {
        var shaped = new Dictionary<string, object?>();
        foreach (var field in requestedFields)
        {
            shaped[field] = field switch
            {
                "id"              => assignment.Id,
                "title"           => assignment.Title,
                "description"     => assignment.Description,
                "dueDate"         => assignment.DueDate.ToString("yyyy-MM-dd"),
                "isOpen"          => assignment.IsOpen,
                "maxPoints"       => assignment.MaxPoints,
                "submissionCount" => assignment.Submissions.Count, // trường tính ra
                _                 => null
            };
        }
        return shaped;
    }
}

// Phản hồi: thành công có Data, thất bại có Errors
sealed record GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)
{
    [JsonIgnore] // tránh lộ khóa "hasErrors" (không thuộc chuẩn GraphQL)
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);
    public static GraphqlResponse FromError(string message) => new(null, [message]);
}
