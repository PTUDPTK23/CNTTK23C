using System.Text.RegularExpressions;

sealed class SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments)
{
    private static readonly string[] SupportedAssignmentFields =
    [
        "id",
        "title",
        "description",
        "dueDate",
        "isOpen",
        "submissionCount",
        "maxPoints",
        "submissions"
    ];

    private static readonly string[] SupportedSubmissionFields =
    [
        "studentCode",
        "status"
    ];

    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
        }

        var tokens = Regex.Matches(
                query,
                @"[A-Za-z_][A-Za-z0-9_]*|[{}]",
                RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(1))
            .Select(token => token.Value)
            .ToArray();

        var rootIndex = Array.FindIndex(tokens, token => token == "assignments");
        if (rootIndex < 0 ||
            rootIndex + 1 >= tokens.Length ||
            tokens[rootIndex + 1] != "{" ||
            !TryParseSelectionSet(tokens, rootIndex + 2, out var fields))
        {
            return GraphqlResponse.FromError(
                "Truy van can co dang: query { assignments { id title } }.");
        }

        if (fields.Count == 0)
        {
            return GraphqlResponse.FromError(
                "Truy van can yeu cau it nhat mot truong cua assignments.");
        }

        var validationError = ValidateAssignmentFields(fields);
        if (validationError is not null)
        {
            return GraphqlResponse.FromError(validationError);
        }

        var result = assignments
            .Select(assignment => ShapeAssignment(assignment, fields))
            .ToArray();
        return new GraphqlResponse(new { assignments = result }, null);
    }

    private static bool TryParseSelectionSet(
        IReadOnlyList<string> tokens,
        int position,
        out List<GraphqlField> fields)
    {
        fields = [];
        while (position < tokens.Count)
        {
            if (tokens[position] == "}")
            {
                return true;
            }

            if (tokens[position] == "{")
            {
                return false;
            }

            var name = tokens[position++];
            List<GraphqlField>? selection = null;
            if (position < tokens.Count && tokens[position] == "{")
            {
                if (!TryParseSelectionSet(tokens, position + 1, out selection))
                {
                    return false;
                }

                position = FindClosingBrace(tokens, position + 1);
                if (position < 0)
                {
                    return false;
                }

                position++;
            }

            fields.Add(new GraphqlField(name, selection));
        }

        return false;
    }

    private static int FindClosingBrace(IReadOnlyList<string> tokens, int position)
    {
        var depth = 1;
        for (var index = position; index < tokens.Count; index++)
        {
            if (tokens[index] == "{")
            {
                depth++;
            }
            else if (tokens[index] == "}" && --depth == 0)
            {
                return index;
            }
        }

        return -1;
    }

    private static string? ValidateAssignmentFields(IReadOnlyList<GraphqlField> fields)
    {
        var unsupportedFields = fields
            .Select(field => field.Name)
            .Distinct(StringComparer.Ordinal)
            .Except(SupportedAssignmentFields, StringComparer.Ordinal)
            .ToArray();
        if (unsupportedFields.Length > 0)
        {
            return $"Truong khong ho tro: {string.Join(", ", unsupportedFields)}.";
        }

        foreach (var field in fields)
        {
            if (field.Name != "submissions" && field.Selection is not null)
            {
                return $"Truong {field.Name} khong ho tro selection long.";
            }

            if (field.Name == "submissions")
            {
                if (field.Selection is null || field.Selection.Count == 0)
                {
                    return "Truong submissions can co it nhat mot truong con.";
                }

                var unsupportedSubmissionFields = field.Selection
                    .Select(child => child.Name)
                    .Distinct(StringComparer.Ordinal)
                    .Except(SupportedSubmissionFields, StringComparer.Ordinal)
                    .ToArray();
                if (unsupportedSubmissionFields.Length > 0)
                {
                    return $"Truong submissions khong ho tro: {string.Join(", ", unsupportedSubmissionFields)}.";
                }

                if (field.Selection.Any(child => child.Selection is not null))
                {
                    return "Khong ho tro selection long sau submissions.";
                }
            }
        }

        return null;
    }

    private static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment,
        IReadOnlyList<GraphqlField> requestedFields)
    {
        var shaped = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in requestedFields.DistinctBy(field => field.Name, StringComparer.Ordinal))
        {
            shaped[field.Name] = field.Name switch
            {
                "id" => assignment.Id,
                "title" => assignment.Title,
                "description" => assignment.Description,
                "dueDate" => assignment.DueDate.ToString("yyyy-MM-dd"),
                "isOpen" => assignment.IsOpen,
                "submissionCount" => assignment.Submissions.Count,
                "maxPoints" => assignment.MaxPoints,
                "submissions" => assignment.Submissions
                    .Select(submission => ShapeSubmission(submission, field.Selection!))
                    .ToArray(),
                _ => null
            };
        }

        return shaped;
    }

    private static Dictionary<string, object?> ShapeSubmission(
        Submission submission,
        IReadOnlyList<GraphqlField> requestedFields)
    {
        var shaped = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in requestedFields.DistinctBy(field => field.Name, StringComparer.Ordinal))
        {
            shaped[field.Name] = field.Name switch
            {
                "studentCode" => submission.StudentCode,
                "status" => submission.Status,
                _ => null
            };
        }

        return shaped;
    }

    private sealed record GraphqlField(string Name, List<GraphqlField>? Selection);
}
