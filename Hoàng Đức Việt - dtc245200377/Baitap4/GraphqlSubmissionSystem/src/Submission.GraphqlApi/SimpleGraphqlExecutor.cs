using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

/// <summary>
/// Executes simple single-root GraphQL queries over in-memory EduSubmit assignments.
/// </summary>
sealed class SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
{
    private static readonly string[] AllowedFields =
    [
        "id",
        "title",
        "description",
        "dueDate",
        "isOpen",
        "submissionCount",
        "maxPoints"
    ];

    private static readonly HashSet<string> AllowedFieldSet =
        new(AllowedFields, StringComparer.Ordinal);

    private static readonly Regex AssignmentsQueryRegex = new(
        @"^\s*(?:query\s*)?\{\s*assignments\s*\{([^{}]*)\}\s*\}\s*$",
        RegexOptions.Compiled | RegexOptions.Singleline);

    public GraphqlResponse Execute(string? query)
    {
        // Nac 1: Kiem tra truy van rong
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlResponse.Fail("Truy van GraphQL khong duoc de trong.");
        }

        // Nac 2: Kiem tra cu phap dang { assignments { ... } }
        var fields = ParseAssignmentFields(query);
        if (fields is null || fields.Count == 0)
        {
            return GraphqlResponse.Fail(
                "Cu phap truy van khong hop le. Hay dung dang: { assignments { id title } } (khong ho tro truy van long).");
        }

        // Nac 3: Kiem tra truong khong duoc ho tro
        var unsupportedFields = fields
            .Where(f => !AllowedFieldSet.Contains(f))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (unsupportedFields.Count > 0)
        {
            return GraphqlResponse.Fail(
                $"Truong khong duoc ho tro: {string.Join(", ", unsupportedFields)}. " +
                $"Cac truong hop le: {string.Join(", ", AllowedFields)}.");
        }

        var uniqueFields = fields.Distinct(StringComparer.Ordinal).ToList();
        var shapedAssignments = assignments
            .Select(assignment => ShapeAssignment(assignment, uniqueFields))
            .ToList();

        return GraphqlResponse.Success(new { assignments = shapedAssignments });
    }

    private static List<string>? ParseAssignmentFields(string query)
    {
        var match = AssignmentsQueryRegex.Match(query);
        if (!match.Success)
        {
            return null;
        }

        return match.Groups[1].Value
            .Split([' ', '\t', '\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }

    private static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment,
        IReadOnlyList<string> fields)
    {
        var shaped = new Dictionary<string, object?>(fields.Count, StringComparer.Ordinal);
        foreach (var field in fields)
        {
            shaped[field] = field switch
            {
                "id" => assignment.Id,
                "title" => assignment.Title,
                "description" => assignment.Description,
                "dueDate" => assignment.DueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "isOpen" => assignment.IsOpen,
                "submissionCount" => assignment.Submissions.Count,
                "maxPoints" => assignment.MaxPoints,
                _ => throw new ArgumentException($"Unsupported field: {field}", nameof(fields))
            };
        }

        return shaped;
    }
}

record GraphqlRequest(string? Query);

record GraphqlError(string Message);

record GraphqlResponse(
    object? Data,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    List<GraphqlError>? Errors = null)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Count: > 0 };

    public static GraphqlResponse Success(object data) => new(data, null);

    public static GraphqlResponse Fail(string message) => new(null, [new GraphqlError(message)]);
}

