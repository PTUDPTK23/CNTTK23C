using System.Text.Json;
using System.Text.Json.Serialization;

sealed class EduSchema
{
    public const string SchemaSdl = """
        type Assignment {
          id: ID!
          title: String!
          description: String!
          dueDate: String!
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
        "id",
        "title",
        "description",
        "dueDate",
        "isOpen",
        "maxPoints",
        "submissionCount"
    };

    private static readonly HashSet<string> SubmissionFields = new(StringComparer.Ordinal)
    {
        "studentCode",
        "status"
    };

    private readonly List<Assignment> _assignments;
    private readonly Lock _gate = new();

    public EduSchema(List<Assignment> assignments)
    {
        _assignments = assignments;
    }

    public GraphqlResponse Execute(GraphqlRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");

        List<GraphqlOperation> operations;
        try
        {
            operations = GraphqlParser.ParseDocument(request.Query);
        }
        catch (GraphqlSyntaxException ex)
        {
            return GraphqlResponse.FromError($"Loi cu phap: {ex.Message}");
        }

        var operation = SelectOperation(operations, request.OperationName, out var opError);
        if (operation is null)
            return GraphqlResponse.FromError(opError!);

        var variables = request.Variables ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var varDef in operation.Variables)
        {
            if (varDef.IsRequired && (!variables.TryGetValue(varDef.Name, out var rawVal) || rawVal.ValueKind == JsonValueKind.Null))
                return GraphqlResponse.FromError($"Thieu bien bat buoc '${varDef.Name}'.");
        }

        var errors = new List<string>();
        ValidateOperation(operation, errors);
        if (errors.Count > 0)
            return GraphqlResponse.FromErrors([.. errors]);

        var data = new Dictionary<string, object?>(StringComparer.Ordinal);

        lock (_gate)
        {
            foreach (var rootField in operation.Selection)
            {
                var value = operation.Kind == OperationKind.Query
                    ? ResolveQueryField(rootField, variables, errors)
                    : ResolveMutationField(rootField, variables, errors);

                if (errors.Count > 0)
                    return GraphqlResponse.FromErrors([.. errors]);

                data[rootField.ResponseKey] = value;
            }
        }

        return GraphqlResponse.FromData(data);
    }

    private static void ValidateOperation(GraphqlOperation operation, List<string> errors)
    {
        foreach (var rootField in operation.Selection)
        {
            if (operation.Kind == OperationKind.Query)
            {
                switch (rootField.Name)
                {
                    case "assignments":
                        ValidateSelectionOnAssignment(rootField, "assignments", errors);
                        break;
                    case "assignment":
                        ValidateSelectionOnAssignment(rootField, "assignment", errors);
                        break;
                    default:
                        RecordError(errors, $"Truong '{rootField.Name}' khong co trong kieu Query.");
                        break;
                }
            }
            else
            {
                if (rootField.Name != "submitAssignment")
                {
                    RecordError(errors, $"Truong '{rootField.Name}' khong co trong kieu Mutation.");
                    continue;
                }

                if (rootField.Selection is null or { Count: 0 })
                {
                    RecordError(errors, "Mutation 'submitAssignment' tra ve Submission nen can chon truong con { ... }.");
                    continue;
                }

                ValidateSelectionOnSubmission(rootField.Selection, errors);
            }
        }
    }

    private static void ValidateSelectionOnAssignment(GraphqlField parentField, string fieldName, List<string> errors)
    {
        if (parentField.Selection is null or { Count: 0 })
        {
            RecordError(errors, $"Truong '{fieldName}' can chon cac truong con trong {{ ... }}.");
            return;
        }

        foreach (var child in parentField.Selection)
        {
            if (child.Name == "submissions")
            {
                if (child.Selection is null or { Count: 0 })
                {
                    RecordError(errors, "Truong 'submissions' can chon cac truong con trong { ... }.");
                    continue;
                }

                ValidateSelectionOnSubmission(child.Selection, errors);
                continue;
            }

            if (!AssignmentScalarFields.Contains(child.Name))
            {
                RecordError(errors, $"Truong '{child.Name}' khong co trong kieu Assignment. Cac truong ho tro: {string.Join(", ", AssignmentScalarFields)}, submissions.");
                continue;
            }

            if (child.Selection is not null)
                RecordError(errors, $"Truong vo huong '{child.Name}' khong the chon truong con.");
        }
    }

    private static void ValidateSelectionOnSubmission(List<GraphqlField> selection, List<string> errors)
    {
        foreach (var field in selection)
        {
            if (!SubmissionFields.Contains(field.Name))
            {
                RecordError(errors, $"Truong '{field.Name}' khong co trong kieu Submission. Cac truong ho tro: studentCode, status.");
                continue;
            }

            if (field.Selection is not null)
                RecordError(errors, $"Truong vo huong '{field.Name}' khong the chon truong con.");
        }
    }

    private static GraphqlOperation? SelectOperation(
        List<GraphqlOperation> operations,
        string? operationName,
        out string? error)
    {
        error = null;

        if (!string.IsNullOrWhiteSpace(operationName))
        {
            var matched = operations.FirstOrDefault(o => string.Equals(o.Name, operationName, StringComparison.Ordinal));
            if (matched is null)
            {
                error = $"Khong tim thay thao tac '{operationName}'.";
                return null;
            }
            return matched;
        }

        if (operations.Count > 1)
        {
            error = "Can chi dinh operationName khi tai lieu co nhieu thao tac.";
            return null;
        }

        return operations[0];
    }

    private object? ResolveQueryField(
        GraphqlField field,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        return field.Name switch
        {
            "assignments" => ResolveAssignments(field, variables, errors),
            "assignment" => ResolveSingleAssignment(field, variables, errors),
            _ => RecordError(errors, $"Truong '{field.Name}' khong co trong kieu Query.")
        };
    }

    private object? ResolveAssignments(
        GraphqlField field,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (field.Selection is null or { Count: 0 })
            return RecordError(errors, "Truong 'assignments' can chon cac truong con trong { ... }.");

        var isOpenFilter = ReadOptionalBool(field, "isOpen", variables, errors);
        if (errors.Count > 0)
            return null;

        var items = _assignments
            .Where(a => isOpenFilter is null || a.IsOpen == isOpenFilter.Value)
            .ToList();

        var result = new List<Dictionary<string, object?>>(items.Count);
        foreach (var assignment in items)
        {
            var shaped = ShapeAssignment(assignment, field.Selection, variables, errors);
            if (errors.Count > 0)
                return null;
            result.Add(shaped);
        }

        return result;
    }

    private object? ResolveSingleAssignment(
        GraphqlField field,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (field.Selection is null or { Count: 0 })
            return RecordError(errors, "Truong 'assignment' can chon cac truong con trong { ... }.");

        var id = ReadRequiredIntId(field, "id", variables, errors);
        if (id is null)
            return null;

        var assignment = _assignments.FirstOrDefault(a => a.Id == id.Value);
        if (assignment is null)
            return null; // Khong tim thay -> data.assignment = null (200 OK)

        return ShapeAssignment(assignment, field.Selection, variables, errors);
    }

    private object? ResolveMutationField(
        GraphqlField field,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (field.Name != "submitAssignment")
            return RecordError(errors, $"Truong '{field.Name}' khong co trong kieu Mutation.");

        if (field.Selection is null or { Count: 0 })
            return RecordError(errors, "Mutation 'submitAssignment' tra ve Submission nen can chon truong con { ... }.");

        var assignmentId = ReadRequiredIntId(field, "assignmentId", variables, errors);
        var studentCode = ReadRequiredString(field, "studentCode", variables, errors);
        if (errors.Count > 0 || assignmentId is null || studentCode is null)
            return null;

        if (string.IsNullOrWhiteSpace(studentCode))
            return RecordError(errors, "Ma sinh vien khong duoc rong.");

        var assignment = _assignments.FirstOrDefault(a => a.Id == assignmentId.Value);
        if (assignment is null)
            return RecordError(errors, "Khong tim thay bai tap.");

        if (!assignment.IsOpen)
            return RecordError(errors, $"Bai tap {assignment.Id} da dong, khong nhan bai nop.");

        var submission = new Submission(studentCode.Trim(), "received");
        assignment.Submissions.Add(submission);

        return ShapeSubmission(submission, field.Selection, errors);
    }

    private static Dictionary<string, object?> ShapeAssignment(
        Assignment assignment,
        List<GraphqlField> selection,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        var shaped = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var field in selection)
        {
            if (field.Name == "submissions")
            {
                if (field.Selection is null or { Count: 0 })
                {
                    RecordError(errors, "Truong 'submissions' can chon cac truong con trong { ... }.");
                    return shaped;
                }

                var statusFilter = ReadOptionalString(field, "status", variables, errors);
                if (errors.Count > 0)
                    return shaped;

                var children = assignment.Submissions
                    .Where(s => statusFilter is null || string.Equals(s.Status, statusFilter, StringComparison.Ordinal))
                    .Select(s => ShapeSubmission(s, field.Selection, errors))
                    .ToArray();

                if (errors.Count > 0)
                    return shaped;

                shaped[field.ResponseKey] = children;
                continue;
            }

            if (!AssignmentScalarFields.Contains(field.Name))
            {
                RecordError(errors, $"Truong '{field.Name}' khong co trong kieu Assignment.");
                return shaped;
            }

            if (field.Selection is not null)
            {
                RecordError(errors, $"Truong vo huong '{field.Name}' khong the chon truong con.");
                return shaped;
            }

            shaped[field.ResponseKey] = field.Name switch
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
        List<GraphqlField> selection,
        List<string> errors)
    {
        var shaped = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var field in selection)
        {
            if (!SubmissionFields.Contains(field.Name))
            {
                RecordError(errors, $"Truong '{field.Name}' khong co trong kieu Submission. Cac truong ho tro: studentCode, status.");
                return shaped;
            }

            if (field.Selection is not null)
            {
                RecordError(errors, $"Truong vo huong '{field.Name}' khong the chon truong con.");
                return shaped;
            }

            shaped[field.ResponseKey] = field.Name switch
            {
                "studentCode" => submission.StudentCode,
                "status" => submission.Status,
                _ => null
            };
        }

        return shaped;
    }

    private static bool? ReadOptionalBool(
        GraphqlField field,
        string argName,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (!field.Arguments.TryGetValue(argName, out var arg))
            return null;

        var resolved = ResolveArgumentRaw(arg, variables, errors);
        if (errors.Count > 0 || resolved is null)
            return null;

        if (resolved is bool b)
            return b;

        if (resolved is JsonElement elem)
        {
            if (elem.ValueKind == JsonValueKind.True) return true;
            if (elem.ValueKind == JsonValueKind.False) return false;
            if (elem.ValueKind == JsonValueKind.Null) return null;
        }

        RecordError(errors, $"Tham so '{argName}' phai co kieu Boolean.");
        return null;
    }

    private static string? ReadOptionalString(
        GraphqlField field,
        string argName,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (!field.Arguments.TryGetValue(argName, out var arg))
            return null;

        var resolved = ResolveArgumentRaw(arg, variables, errors);
        if (errors.Count > 0 || resolved is null)
            return null;

        if (resolved is string s)
            return s;

        if (resolved is JsonElement elem)
        {
            if (elem.ValueKind == JsonValueKind.String) return elem.GetString();
            if (elem.ValueKind == JsonValueKind.Null) return null;
        }

        RecordError(errors, $"Tham so '{argName}' phai co kieu String.");
        return null;
    }

    private static string? ReadRequiredString(
        GraphqlField field,
        string argName,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (!field.Arguments.TryGetValue(argName, out var arg))
        {
            RecordError(errors, $"Thieu tham so bat buoc '{argName}'.");
            return null;
        }

        var resolved = ResolveArgumentRaw(arg, variables, errors);
        if (errors.Count > 0)
            return null;

        if (resolved is string s)
            return s;

        if (resolved is JsonElement elem && elem.ValueKind == JsonValueKind.String)
            return elem.GetString();

        RecordError(errors, $"Tham so '{argName}' phai co kieu String!.");
        return null;
    }

    private static int? ReadRequiredIntId(
        GraphqlField field,
        string argName,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (!field.Arguments.TryGetValue(argName, out var arg))
        {
            RecordError(errors, $"Thieu tham so bat buoc '{argName}'.");
            return null;
        }

        var resolved = ResolveArgumentRaw(arg, variables, errors);
        if (errors.Count > 0)
            return null;

        if (resolved is int intVal)
            return intVal;

        if (resolved is string strVal && int.TryParse(strVal, out var parsedFromStr))
            return parsedFromStr;

        if (resolved is JsonElement elem)
        {
            if (elem.ValueKind == JsonValueKind.Number && elem.TryGetInt32(out var jsonInt))
                return jsonInt;
            if (elem.ValueKind == JsonValueKind.String && int.TryParse(elem.GetString(), out var jsonParsed))
                return jsonParsed;
        }

        RecordError(errors, $"Tham so '{argName}' phai la ID hop le.");
        return null;
    }

    private static object? ResolveArgumentRaw(
        GraphqlArgumentValue arg,
        Dictionary<string, JsonElement> variables,
        List<string> errors)
    {
        if (arg.Kind != ArgumentValueKind.Variable)
            return arg.Value;

        var varName = (string)arg.Value!;
        if (!variables.TryGetValue(varName, out var jsonValue))
        {
            RecordError(errors, $"Thieu gia tri cho bien '${varName}' trong variables.");
            return null;
        }

        return jsonValue.ValueKind == JsonValueKind.Null ? null : jsonValue;
    }

    private static object? RecordError(List<string> errors, string message)
    {
        errors.Add(message);
        return null;
    }
}

sealed record GraphqlRequest(
    string? Query,
    Dictionary<string, JsonElement>? Variables = null,
    string? OperationName = null);

sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);

    public static GraphqlResponse FromError(string message) => new(null, [message]);

    public static GraphqlResponse FromErrors(string[] errors) => new(null, errors);
}
