using System.Text.RegularExpressions;

sealed class SimpleGraphqlExecutor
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

    private static readonly Regex AssignmentsRegex = new(
        @"assignments\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly IReadOnlyList<Assignment> _assignments;

    public SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
    {
        _assignments = assignments;
    }

    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
        }

        var requestedFields = ParseAssignmentFields(query);
        if (requestedFields.Length == 0)
        {
            return GraphqlResponse.FromError("Truy van can co dang: query { assignments { id title } }.");
        }

        var unsupportedFields = requestedFields
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();

        if (unsupportedFields.Length > 0)
        {
            return GraphqlResponse.FromError($"Truong khong ho tro: {string.Join(", ", unsupportedFields)}.");
        }

        var shapedAssignments = _assignments
            .Select(assignment => ShapeAssignment(assignment, requestedFields))
            .ToList();

        return GraphqlResponse.FromData(new Dictionary<string, object?>
        {
            ["assignments"] = shapedAssignments
        });
    }

    private static string[] ParseAssignmentFields(string query)
    {
        var match = AssignmentsRegex.Match(query);
        if (!match.Success)
        {
            return [];
        }

        return match.Groups["fields"].Value
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static Dictionary<string, object?> ShapeAssignment(Assignment assignment, string[] requestedFields)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var field in requestedFields)
        {
            result[field] = field switch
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

        return result;
    }
}
