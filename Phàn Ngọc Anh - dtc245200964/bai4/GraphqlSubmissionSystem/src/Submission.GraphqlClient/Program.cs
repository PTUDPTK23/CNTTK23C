using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };
var prettyJsonOptions = new JsonSerializerOptions { WriteIndented = true };

var compactQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

var dashboardQuery = """
query {
  assignments {
    id
    title
    dueDate
    maxPoints
    submissionCount
  }
}
""";

var invalidQuery = """
query {
  assignments {
    id
    score
  }
}
""";

try
{
    await SendGraphqlQueryAsync(http, "1. Truy van gon cho danh sach bai tap (Sinh vien)", compactQuery, prettyJsonOptions);
    await SendGraphqlQueryAsync(http, "2. Truy van cho bang dieu khien giang vien (kem maxPoints)", dashboardQuery, prettyJsonOptions);
    await SendGraphqlQueryAsync(http, "3. Truy van loi - truong khong ho tro", invalidQuery, prettyJsonOptions);

    // Do va so sanh kich thuoc byte giua REST va GraphQL
    var restBytes = await http.GetByteArrayAsync("/api/assignments");
    var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
    var gqlBytes = await gqlResponse.Content.ReadAsByteArrayAsync();

    Console.WriteLine("=== SO SANH KICH THUOC PHAN HOI MAN HINH DANH SACH ===");
    Console.WriteLine($"REST GET /api/assignments : {restBytes.Length} byte (tra du moi truong)");
    Console.WriteLine($"GraphQL POST /graphql     : {gqlBytes.Length} byte (chi lay id, title, isOpen)");
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"Loi ket noi may chu ({baseUrl}): {ex.Message}");
}
catch (Exception ex)
{
    Console.WriteLine($"Da xay ra loi: {ex.Message}");
}

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string label,
    string query,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine($"=== {label} ===");
    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errText = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : response.ReasonPhrase;
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errText}\n");
        return;
    }

    var formatted = JsonSerializer.Serialize(body?.Data, jsonOptions);
    Console.WriteLine(formatted + "\n");
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
