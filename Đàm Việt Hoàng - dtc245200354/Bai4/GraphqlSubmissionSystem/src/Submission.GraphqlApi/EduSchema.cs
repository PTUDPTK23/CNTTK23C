using System.Text.Json;

namespace Submission.GraphqlApi;

public sealed class EduSchema(List<Assignment> assignments)
{
    private readonly object _sync = new();

    public const string SchemaSdl = """
        type Assignment {
          id: ID!
          title: String!
          description: String
          dueDate: String
          isOpen: Boolean!
          maxPoints: Int!
          submissionCount: Int!
          submissions(status: String): [Submission!]!
        }

        type Submission {
          studentCode: String!
          status: String!
        }

        type Query {
          assignments(isOpen: Boolean): [Assignment!]!
          assignment(id: ID!): Assignment
        }

        type Mutation {
          submitAssignment(assignmentId: ID!, studentCode: String!): Submission!
        }
        """;

    private static readonly HashSet<string> AssignmentScalarFields = new(StringComparer.Ordinal)
    {
        "id", "title", "description", "dueDate", "isOpen", "maxPoints", "submissionCount"
    };

    private static readonly HashSet<string> SubmissionFields = new(StringComparer.Ordinal)
    {
        "studentCode", "status"
    };

    public GraphqlResponse Execute(GraphqlRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");

        GraphqlDocument doc;
        try
        {
            doc = GraphqlParser.Parse(request.Query);
        }
        catch (GraphqlSyntaxException ex)
        {
            return GraphqlResponse.FromError(ex.Message);
        }

        var vars = ResolveVariables(doc.Variables, request.Variables, out var varError);
        if (varError is not null)
            return GraphqlResponse.FromError(varError);

        var validationError = ValidateDocument(doc);
        if (validationError is not null)
            return GraphqlResponse.FromError(validationError);

        var data = new Dictionary<string, object?>();

        try
        {
            if (doc.Operation == OperationType.Query)
            {
                foreach (var rootField in doc.SelectionSet)
                {
                    data[rootField.ResponseKey] = ResolveQueryField(rootField, vars);
                }
            }
            else
            {
                foreach (var rootField in doc.SelectionSet)
                {
                    data[rootField.ResponseKey] = ResolveMutationField(rootField, vars);
                }
            }
        }
        catch (GraphqlExecutionException ex)
        {
            return GraphqlResponse.FromError(ex.Message);
        }

        return GraphqlResponse.FromData(data);
    }

    private static Dictionary<string, JsonElement> ResolveVariables(
        IReadOnlyList<VariableDefinition> definitions,
        Dictionary<string, JsonElement>? provided,
        out string? error)
    {
        error = null;
        var resolved = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var def in definitions)
        {
            if (provided is not null && provided.TryGetValue(def.Name, out var val) && val.ValueKind != JsonValueKind.Null)
            {
                resolved[def.Name] = val;
            }
            else if (def.IsRequired)
            {
                error = $"Thieu gia tri cho bien bat buoc '${def.Name}'.";
                return resolved;
            }
        }

        return resolved;
    }

    private static string? ValidateDocument(GraphqlDocument doc)
    {
        var definedVarNames = doc.Variables.Select(v => v.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var root in doc.SelectionSet)
        {
            var err = doc.Operation == OperationType.Query
                ? ValidateQueryField(root, definedVarNames)
                : ValidateMutationField(root, definedVarNames);

            if (err is not null)
                return err;
        }

        return null;
    }

    private static string? ValidateQueryField(GraphqlField field, HashSet<string> definedVars)
    {
        switch (field.Name)
        {
            case "assignments":
                foreach (var arg in field.Arguments)
                {
                    if (arg.Key != "isOpen")
                        return $"Tham so '{arg.Key}' khong ho tro cho truong 'assignments'.";
                    if (CheckVarRef(arg.Value, definedVars) is { } varErr)
                        return varErr;
                }
                return ValidateAssignmentSelection(field.SelectionSet, definedVars, "assignments");

            case "assignment":
                if (!field.Arguments.ContainsKey("id"))
                    return "Truong 'assignment' bat buoc phai co tham so 'id'.";
                foreach (var arg in field.Arguments)
                {
                    if (arg.Key != "id")
                        return $"Tham so '{arg.Key}' khong ho tro cho truong 'assignment'.";
                    if (CheckVarRef(arg.Value, definedVars) is { } varErr)
                        return varErr;
                }
                return ValidateAssignmentSelection(field.SelectionSet, definedVars, "assignment");

            default:
                return $"Truong '{field.Name}' khong co trong kieu Query.";
        }
    }

    private static string? ValidateMutationField(GraphqlField field, HashSet<string> definedVars)
    {
        if (field.Name != "submitAssignment")
            return $"Truong '{field.Name}' khong co trong kieu Mutation.";

        if (!field.Arguments.ContainsKey("assignmentId") || !field.Arguments.ContainsKey("studentCode"))
            return "Mutation 'submitAssignment' bat buoc co 'assignmentId' va 'studentCode'.";

        foreach (var arg in field.Arguments)
        {
            if (arg.Key is not ("assignmentId" or "studentCode"))
                return $"Tham so '{arg.Key}' khong ho tro cho 'submitAssignment'.";
            if (CheckVarRef(arg.Value, definedVars) is { } varErr)
                return varErr;
        }

        return ValidateSubmissionSelection(field.SelectionSet, "submitAssignment");
    }

    private static string? ValidateAssignmentSelection(
        IReadOnlyList<GraphqlField>? selection,
        HashSet<string> definedVars,
        string parentName)
    {
        if (selection is null or { Count: 0 })
            return $"Truong '{parentName}' tra ve kieu Assignment nen bat buoc chon truong con {{ ... }}.";

        foreach (var f in selection)
        {
            if (f.Name == "submissions")
            {
                foreach (var arg in f.Arguments)
                {
                    if (arg.Key != "status")
                        return $"Tham so '{arg.Key}' khong ho tro cho truong 'submissions'.";
                    if (CheckVarRef(arg.Value, definedVars) is { } varErr)
                        return varErr;
                }
                if (ValidateSubmissionSelection(f.SelectionSet, "submissions") is { } subErr)
                    return subErr;
            }
            else if (AssignmentScalarFields.Contains(f.Name))
            {
                if (f.SelectionSet is not null)
                    return $"Truong vo huong '{f.Name}' khong the co tap chon con {{ ... }}.";
            }
            else
            {
                return $"Truong khong ho tro: {f.Name}. Truong '{f.Name}' khong co trong kieu Assignment.";
            }
        }

        return null;
    }

    private static string? ValidateSubmissionSelection(IReadOnlyList<GraphqlField>? selection, string parentName)
    {
        if (selection is null or { Count: 0 })
            return $"Truong '{parentName}' tra ve kieu Submission nen bat buoc chon truong con {{ ... }}.";

        foreach (var f in selection)
        {
            if (!SubmissionFields.Contains(f.Name))
                return $"Truong '{f.Name}' khong co trong kieu Submission (ho tro: studentCode, status).";
            if (f.SelectionSet is not null)
                return $"Truong vo huong '{f.Name}' khong the co tap chon con {{ ... }}.";
        }

        return null;
    }

    private static string? CheckVarRef(GraphqlValue val, HashSet<string> definedVars)
    {
        if (val is GraphqlValue.VariableRef vr && !definedVars.Contains(vr.Name))
            return $"Bien '${vr.Name}' chua duoc khai bao sau ten thao tac.";
        return null;
    }

    private object? ResolveQueryField(GraphqlField field, Dictionary<string, JsonElement> vars)
    {
        lock (_sync)
        {
            if (field.Name == "assignments")
            {
                bool? isOpenFilter = field.Arguments.TryGetValue("isOpen", out var isOpenVal)
                    ? ResolveOptionalBool(isOpenVal, vars, "isOpen")
                    : null;

                return assignments
                    .Where(a => isOpenFilter is null || a.IsOpen == isOpenFilter.Value)
                    .Select(a => ShapeAssignment(a, field.SelectionSet!, vars))
                    .ToArray();
            }

            if (field.Name == "assignment")
            {
                var id = ResolveIdAsInt(field.Arguments["id"], vars, "id");
                var found = assignments.FirstOrDefault(a => a.Id == id);
                return found is null ? null : ShapeAssignment(found, field.SelectionSet!, vars);
            }
        }

        throw new GraphqlExecutionException($"Truong '{field.Name}' khong duoc ho tro.");
    }

    private object? ResolveMutationField(GraphqlField field, Dictionary<string, JsonElement> vars)
    {
        if (field.Name != "submitAssignment")
            throw new GraphqlExecutionException($"Mutation '{field.Name}' khong duoc ho tro.");

        var assignmentId = ResolveIdAsInt(field.Arguments["assignmentId"], vars, "assignmentId");
        var studentCode = ResolveRequiredString(field.Arguments["studentCode"], vars, "studentCode");

        if (string.IsNullOrWhiteSpace(studentCode))
            throw new GraphqlExecutionException("Ma sinh vien (studentCode) khong duoc rong.");

        lock (_sync)
        {
            var assignment = assignments.FirstOrDefault(a => a.Id == assignmentId);
            if (assignment is null)
                throw new GraphqlExecutionException($"Khong tim thay bai tap {assignmentId}.");

            if (!assignment.IsOpen)
                throw new GraphqlExecutionException($"Bai tap {assignment.Id} da dong, khong nhan bai nop.");

            var created = new Submission(studentCode.Trim(), "received");
            assignment.Submissions.Add(created);
            return ShapeSubmission(created, field.SelectionSet!);
        }
    }

    private static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment,
        IReadOnlyList<GraphqlField> fields,
        Dictionary<string, JsonElement> vars)
    {
        var shaped = new Dictionary<string, object?>();
        foreach (var f in fields)
        {
            if (f.Name == "submissions")
            {
                string? statusFilter = f.Arguments.TryGetValue("status", out var stVal)
                    ? ResolveOptionalString(stVal, vars, "status")
                    : null;

                shaped[f.ResponseKey] = assignment.Submissions
                    .Where(s => statusFilter is null || string.Equals(s.Status, statusFilter, StringComparison.Ordinal))
                    .Select(s => ShapeSubmission(s, f.SelectionSet!))
                    .ToArray();
                continue;
            }

            shaped[f.ResponseKey] = f.Name switch
            {
                "id" => assignment.Id,
                "title" => assignment.Title,
                "description" => assignment.Description,
                "dueDate" => assignment.DueDate.ToString("yyyy-MM-dd"),
                "isOpen" => assignment.IsOpen,
                "maxPoints" => assignment.MaxPoints,
                "submissionCount" => assignment.Submissions.Count,
                _ => null
            };
        }
        return shaped;
    }

    private static Dictionary<string, object?> ShapeSubmission(
        Submission submission,
        IReadOnlyList<GraphqlField> fields)
    {
        var shaped = new Dictionary<string, object?>();
        foreach (var f in fields)
        {
            shaped[f.ResponseKey] = f.Name switch
            {
                "studentCode" => submission.StudentCode,
                "status" => submission.Status,
                _ => null
            };
        }
        return shaped;
    }

    private static int ResolveIdAsInt(GraphqlValue val, Dictionary<string, JsonElement> vars, string argName)
    {
        switch (val)
        {
            case GraphqlValue.IntValue iv:
                return iv.Value;
            case GraphqlValue.StringValue sv when int.TryParse(sv.Value, out var parsed):
                return parsed;
            case GraphqlValue.VariableRef vr when vars.TryGetValue(vr.Name, out var je):
                if (je.ValueKind == JsonValueKind.Number && je.TryGetInt32(out var num))
                    return num;
                if (je.ValueKind == JsonValueKind.String && int.TryParse(je.GetString(), out var strNum))
                    return strNum;
                break;
        }
        throw new GraphqlExecutionException($"Tham so '{argName}' phai la so nguyen ID hop le.");
    }

    private static string ResolveRequiredString(GraphqlValue val, Dictionary<string, JsonElement> vars, string argName)
    {
        var str = ResolveOptionalString(val, vars, argName);
        if (str is null)
            throw new GraphqlExecutionException($"Tham so '{argName}' khong duoc null.");
        return str;
    }

    private static string? ResolveOptionalString(GraphqlValue val, Dictionary<string, JsonElement> vars, string argName)
    {
        switch (val)
        {
            case GraphqlValue.NullValue:
                return null;
            case GraphqlValue.StringValue sv:
                return sv.Value;
            case GraphqlValue.VariableRef vr:
                if (!vars.TryGetValue(vr.Name, out var je) || je.ValueKind == JsonValueKind.Null)
                    return null;
                if (je.ValueKind == JsonValueKind.String)
                    return je.GetString();
                break;
        }
        throw new GraphqlExecutionException($"Tham so '{argName}' phai la kieu String.");
    }

    private static bool? ResolveOptionalBool(GraphqlValue val, Dictionary<string, JsonElement> vars, string argName)
    {
        switch (val)
        {
            case GraphqlValue.NullValue:
                return null;
            case GraphqlValue.BoolValue bv:
                return bv.Value;
            case GraphqlValue.VariableRef vr:
                if (!vars.TryGetValue(vr.Name, out var je) || je.ValueKind == JsonValueKind.Null)
                    return null;
                if (je.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    return je.GetBoolean();
                break;
        }
        throw new GraphqlExecutionException($"Tham so '{argName}' phai la kieu Boolean.");
    }

    private sealed class GraphqlExecutionException(string message) : Exception(message);
}
