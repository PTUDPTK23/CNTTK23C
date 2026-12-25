using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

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
    await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery, jsonOptions);
    await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery, jsonOptions);
    await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery, jsonOptions);

    var restBytes = await http.GetByteArrayAsync("/api/assignments");
    var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
    var gqlBytes = await gqlResponse.Content.ReadAsByteArrayAsync();

    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");
    Console.WriteLine($"REST    GET  /api/assignments : {restBytes.Length} byte (du moi truong)");
    Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes.Length} byte (id, title, isOpen)");
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"Loi ket noi toi {baseUrl}: {ex.Message}");
}

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string title,
    string query,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errors = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : response.ReasonPhrase;
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
        Console.WriteLine();
        return;
    }

    Console.WriteLine(JsonSerializer.Serialize(body?.Data, jsonOptions));
    Console.WriteLine();
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
