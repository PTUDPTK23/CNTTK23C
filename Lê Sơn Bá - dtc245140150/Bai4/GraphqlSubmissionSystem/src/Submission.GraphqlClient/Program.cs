using System.Diagnostics;
using System.Net.Http.Json;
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
    maxPoints
    submissionCount
  }
}
""";

var maxPointsQuery = """
query {
  assignments {
    id
    title
    maxPoints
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
await SendGraphqlQueryAsync(http, "BT1 - Truy van truong maxPoints", maxPointsQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);
await ComparePayloadSizesAsync(http, compactQuery);
await RunBenchmark10CallsAsync(http);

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
            var err = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : "Khong ro loi";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {err}");
            Console.WriteLine();
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi: {ex.Message}");
        Console.WriteLine();
    }
}

static async Task ComparePayloadSizesAsync(HttpClient http, string compactQuery)
{
    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");

    try
    {
        var restBytes = (await http.GetByteArrayAsync("/api/assignments")).Length;
        var gqlResp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlBytes = (await gqlResp.Content.ReadAsByteArrayAsync()).Length;

        var saving = restBytes > 0 ? (1.0 - (double)gqlBytes / restBytes) * 100.0 : 0.0;
        Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Giam                          : {saving:F1}%");
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi khi do byte: {ex.Message}");
        Console.WriteLine();
    }
}

static async Task RunBenchmark10CallsAsync(HttpClient http)
{
    const int iterations = 10;
    var benchmarkQuery = "query { assignments { id title } }";

    Console.WriteLine("BT3 - Do hieu nang 10 lan goi (id, title)");
    Console.WriteLine("-----------------------------------------");

    try
    {
        long restTotalBytes = 0;
        var swRest = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var bytes = await http.GetByteArrayAsync("/api/assignments");
            restTotalBytes += bytes.Length;
        }
        swRest.Stop();

        long gqlTotalBytes = 0;
        var swGql = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var resp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(benchmarkQuery));
            var bytes = await resp.Content.ReadAsByteArrayAsync();
            gqlTotalBytes += bytes.Length;
        }
        swGql.Stop();

        Console.WriteLine($"REST    GET  /api/assignments x{iterations} : {restTotalBytes} byte, {swRest.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"GraphQL POST /graphql         x{iterations} : {gqlTotalBytes} byte, {swGql.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi khi benchmark: {ex.Message}");
        Console.WriteLine();
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
