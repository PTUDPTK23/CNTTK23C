using System.Net.Http.Json;
using System.Text.Json;
using System.Diagnostics;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient
{
    BaseAddress = new Uri($"{baseUrl.TrimEnd('/')}/")
};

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

var nestedQuery = """
    query {
      assignments {
        id
        title
        submissions {
          studentCode
          status
        }
      }
    }
    """;

await SendGraphqlQueryAsync(http, "Danh sach bai tap cho sinh vien", compactQuery);
await SendGraphqlQueryAsync(http, "Bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "Truy van loi", invalidQuery);
await SendGraphqlQueryAsync(http, "Truy van long BT2", nestedQuery);

var (restBytes, restMilliseconds) = await MeasureRestAsync(http);
var (graphqlBytes, graphqlMilliseconds) = await MeasureGraphqlAsync(http);
Console.WriteLine($"Do 10 lan REST GET /api/assignments: {restBytes} byte, {restMilliseconds:F1} ms");
Console.WriteLine($"Do 10 lan GraphQL POST /graphql: {graphqlBytes} byte, {graphqlMilliseconds:F1} ms");

static async Task<int> SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    using var response = await http.PostAsJsonAsync("graphql", new GraphqlRequest(query));
    var rawBody = await response.Content.ReadAsByteArrayAsync();

    if (!response.IsSuccessStatusCode)
    {
        var errorBody = JsonSerializer.Deserialize<GraphqlResponse>(
            rawBody,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Console.WriteLine(
            $"Loi {(int)response.StatusCode}: {string.Join("; ", errorBody?.Errors ?? ["Khong doc duoc loi tu may chu."])}");
        return rawBody.Length;
    }

    using var document = JsonDocument.Parse(rawBody);
    Console.WriteLine(document.RootElement.GetProperty("data").GetRawText());
    return rawBody.Length;
}

static async Task<(long Bytes, double Milliseconds)> MeasureRestAsync(HttpClient http)
{
    var stopwatch = Stopwatch.StartNew();
    long bytes = 0;
    for (var i = 0; i < 10; i++)
    {
        using var response = await http.GetAsync("api/assignments");
        response.EnsureSuccessStatusCode();
        bytes += (await response.Content.ReadAsByteArrayAsync()).Length;
    }

    stopwatch.Stop();
    return (bytes, stopwatch.Elapsed.TotalMilliseconds);
}

static async Task<(long Bytes, double Milliseconds)> MeasureGraphqlAsync(HttpClient http)
{
    const string query = "query { assignments { id title } }";
    var stopwatch = Stopwatch.StartNew();
    long bytes = 0;
    for (var i = 0; i < 10; i++)
    {
        using var response = await http.PostAsJsonAsync("graphql", new GraphqlRequest(query));
        response.EnsureSuccessStatusCode();
        bytes += (await response.Content.ReadAsByteArrayAsync()).Length;
    }

    stopwatch.Stop();
    return (bytes, stopwatch.Elapsed.TotalMilliseconds);
}

sealed record GraphqlRequest(string Query);
sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
