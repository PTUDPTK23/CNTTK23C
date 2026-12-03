using System.Text.Json;
using System.Text.RegularExpressions;

namespace EduSubmit.Api;

public sealed class SimpleGraphqlExecutor
{
    private readonly IReadOnlyList<Assignment> _assignments;
    private readonly Func<CreateSubmissionRequest, Submission?> _submit;
    public SimpleGraphqlExecutor(IReadOnlyList<Assignment> assignments, Func<CreateSubmissionRequest, Submission?> submit) { _assignments = assignments; _submit = submit; }

    public object Execute(GraphQlRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query)) return new { data = (object?)null, errors = new[] { new GraphQlError("Query is required") } };
        try
        {
            var query = request.Query.Replace("\n", " ").Replace("\r", " ");
            var data = new Dictionary<string, object?>();
            if (query.Contains("submitAssignment", StringComparison.Ordinal)) data["submitAssignment"] = ExecuteMutation(query, request.Variables ?? new());
            else if (query.Contains("books", StringComparison.Ordinal)) data[GetAlias(query, "books")] = _assignments.Select(a => new { id = a.Id, title = a.Title, description = a.Description }).ToArray();
            else if (query.Contains("book", StringComparison.Ordinal))
            {
                var id = ReadIntArgument(query, "book", "id", request.Variables);
                var book = _assignments.FirstOrDefault(a => a.Id == id);
                data[GetAlias(query, "book")] = book is null ? null : new { id = book.Id, title = book.Title, description = book.Description };
            }
            else return new { data = (object?)null, errors = new[] { new GraphQlError("Field is not supported") } };
            return new { data, errors = Array.Empty<GraphQlError>() };
        }
        catch (Exception ex) { return new { data = (object?)null, errors = new[] { new GraphQlError(ex.Message) } }; }
    }

    private object? ExecuteMutation(string query, Dictionary<string, object?> variables)
    {
        var assignmentId = ReadIntArgument(query, "submitAssignment", "assignmentId", variables);
        var studentCode = ReadStringArgument(query, "studentCode", variables);
        var repositoryUrl = ReadStringArgument(query, "repositoryUrl", variables);
        var submission = _submit(new CreateSubmissionRequest(assignmentId, studentCode, repositoryUrl));
        return submission is null ? null : new { id = submission.Id, assignmentId = submission.AssignmentId, studentCode = submission.StudentCode, status = submission.Status };
    }

    private static string GetAlias(string query, string field)
    {
        var match = Regex.Match(query, $@"(?<alias>\w+)\s*:\s*{field}\b");
        return match.Success ? match.Groups["alias"].Value : field;
    }

    private static int ReadIntArgument(string query, string field, string argument, Dictionary<string, object?>? variables)
    {
        var match = Regex.Match(query, $@"{field}\s*\([^)]*?{argument}\s*:\s*(?<value>\$?\w+)");
        if (!match.Success) throw new InvalidOperationException($"Argument '{argument}' is required");
        var value = match.Groups["value"].Value;
        if (value.StartsWith('$')) value = Convert.ToString(variables?.GetValueOrDefault(value[1..])) ?? "";
        return int.TryParse(value, out var result) ? result : throw new InvalidOperationException($"Argument '{argument}' must be an integer");
    }

    private static string ReadStringArgument(string query, string argument, Dictionary<string, object?>? variables)
    {
        var pattern = argument + "\\s*:\\s*(?<value>\\$\\w+|\"[^\"]*\")";
        var match = Regex.Match(query, pattern);
        if (!match.Success) throw new InvalidOperationException($"Argument '{argument}' is required");
        var value = match.Groups["value"].Value;
        if (value.StartsWith('$')) return Convert.ToString(variables?.GetValueOrDefault(value[1..])) ?? "";
        return JsonSerializer.Deserialize<string>(value) ?? "";
    }
}
