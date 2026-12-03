using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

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

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

await ComparePayloadBytesAsync(http, compactQuery);

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            var errText = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : response.ReasonPhrase ?? "Unknown error";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errText}");
            Console.WriteLine();
            return;
        }

        var json = JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine(json);
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi: {ex.Message}");
        Console.WriteLine();
    }
}

static async Task ComparePayloadBytesAsync(HttpClient http, string compactQuery)
{
    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");

    try
    {
        var restBytes = await http.GetByteArrayAsync("/api/assignments");
        var gqlResp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlRaw = await gqlResp.Content.ReadAsStringAsync();
        var gqlBytes = Encoding.UTF8.GetByteCount(gqlRaw);

        var ratio = restBytes.Length > 0
            ? (1.0 - (double)gqlBytes / restBytes.Length) * 100.0
            : 0.0;

        Console.WriteLine($"REST    GET  /api/assignments : {restBytes.Length} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                     : {ratio:F1}%");
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi khi do byte: {ex.Message}");
        Console.WriteLine();
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
