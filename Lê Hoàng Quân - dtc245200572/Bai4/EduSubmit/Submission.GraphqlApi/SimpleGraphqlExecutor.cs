using System.Globalization;
using System.Text.RegularExpressions;

public sealed class SimpleGraphqlExecutor
{
    private static readonly HashSet<string> SupportedFields =
        new(["id", "title", "description", "dueDate", "isOpen", "submissionCount"], StringComparer.Ordinal);

    private static readonly Regex AssignmentsSelection = new(
        @"^\s*(?:query(?:\s+[A-Za-z_][A-Za-z0-9_]*)?\s*)?\{\s*assignments\s*\{(?<fields>[^{}]*)\}\s*\}\s*$",
        RegexOptions.Compiled);

    private static readonly Regex FieldName =
        new(@"\b[A-Za-z_][A-Za-z0-9_]*\b", RegexOptions.Compiled);

    public IResult Execute(string? query, IReadOnlyList<Assignment> assignments)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlErrors.BadRequest("Query must not be empty.");
        }

        var selection = AssignmentsSelection.Match(query);
        if (!selection.Success)
        {
            return GraphqlErrors.BadRequest("Expected query { assignments { ... } }.");
        }

        var fields = FieldName.Matches(selection.Groups["fields"].Value)
            .Select(match => match.Value)
            .ToList();

        if (fields.Count == 0)
        {
            return GraphqlErrors.BadRequest("Select at least one assignment field.");
        }

        var unsupportedFields = fields.Where(field => !SupportedFields.Contains(field)).Distinct();
        if (unsupportedFields.Any())
        {
            return GraphqlErrors.BadRequest(
                $"Unsupported assignment field(s): {string.Join(", ", unsupportedFields)}.");
        }

        var shapedAssignments = assignments
            .Select(assignment => ShapeAssignment(assignment, fields))
            .ToArray();

        return Results.Ok(new { data = new { assignments = shapedAssignments } });
    }

    private static Dictionary<string, object?> ShapeAssignment(Assignment assignment, IEnumerable<string> fields)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in fields.Distinct(StringComparer.Ordinal))
        {
            result[field] = field switch
            {
                "id" => assignment.Id,
                "title" => assignment.Title,
                "description" => assignment.Description,
                "dueDate" => assignment.DueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "isOpen" => assignment.IsOpen,
                "submissionCount" => assignment.Submissions.Count,
                _ => throw new InvalidOperationException($"Unexpected validated field '{field}'.")
            };
        }

        return result;
    }
}
