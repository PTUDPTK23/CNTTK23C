using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

var studentListQuery = """
query {
  assignments {
    id
    title
    isOpen
    maxPoints
  }
}
""";

var lecturerDashboardQuery = """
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

var compactBenchmarkQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

await SendGraphqlQueryAsync(http, "Truy van 1 - Man hinh danh sach sinh vien (co maxPoints)", studentListQuery);
Console.WriteLine();
await SendGraphqlQueryAsync(http, "Truy van 2 - Bang dieu khien giang vien", lecturerDashboardQuery);
Console.WriteLine();
await SendGraphqlQueryAsync(http, "Truy van 3 - Truy van loi (truong khong ho tro: score)", invalidQuery);
Console.WriteLine();
await ComparePayloadBytesAsync(http, compactBenchmarkQuery);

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
            var errors = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : response.ReasonPhrase;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi: {ex.Message}");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Loi doc JSON: {ex.Message}");
    }
}

static async Task ComparePayloadBytesAsync(HttpClient http, string compactQuery)
{
    const string title = "Do hieu nang - So sanh kich thuoc phan hoi REST vs GraphQL";
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var restResponse = await http.GetAsync("/api/assignments");
        var restJson = await restResponse.Content.ReadAsStringAsync();
        var restBytes = Encoding.UTF8.GetByteCount(restJson);

        var graphqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var graphqlJson = await graphqlResponse.Content.ReadAsStringAsync();
        var graphqlBytes = Encoding.UTF8.GetByteCount(graphqlJson);

        var savedPercent = restBytes > 0
            ? Math.Round((1.0 - (double)graphqlBytes / restBytes) * 100, 1)
            : 0;

        Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong + submissions)");
        Console.WriteLine($"GraphQL POST /graphql         : {graphqlBytes} byte (chi lay id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                     : {restBytes - graphqlBytes} byte ({savedPercent}%)");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi khi do byte: {ex.Message}");
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
