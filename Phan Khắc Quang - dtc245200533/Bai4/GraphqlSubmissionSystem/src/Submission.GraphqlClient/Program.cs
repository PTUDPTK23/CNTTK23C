using System.Diagnostics;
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
await SendGraphqlQueryAsync(http, "BT1 - Truy van co truong maxPoints", maxPointsQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

await CompareResponseSizeAsync(http, compactQuery);
await BenchmarkTenCallsAsync(http);

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var rawBody = await response.Content.ReadAsStringAsync();
        GraphqlResponse? body = null;
        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            try
            {
                body = JsonSerializer.Deserialize<GraphqlResponse>(
                    rawBody,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException)
            {
                // Non-JSON response body
            }
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : string.IsNullOrWhiteSpace(rawBody) ? response.ReasonPhrase : rawBody;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errorMessage}");
            Console.WriteLine();
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Errors: {string.Join("; ", body.Errors)}");
        }

        var formatted = JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine(formatted);
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang khi goi may chu: {ex.Message}");
        Console.WriteLine();
    }
}

static async Task CompareResponseSizeAsync(HttpClient http, string compactQuery)
{
    const string title = "So sanh kich thuoc phan hoi cho man hinh danh sach";
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var restResponse = await http.GetAsync("/api/assignments");
        var restBytes = Encoding.UTF8.GetByteCount(await restResponse.Content.ReadAsStringAsync());

        var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlBytes = Encoding.UTF8.GetByteCount(await gqlResponse.Content.ReadAsStringAsync());

        var savedPercent = restBytes > 0 ? (1.0 - (double)gqlBytes / restBytes) * 100.0 : 0;

        Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                     : {savedPercent:F1}%");
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang khi so sanh byte: {ex.Message}");
        Console.WriteLine();
    }
}

static async Task BenchmarkTenCallsAsync(HttpClient http)
{
    const string title = "BT3 - Do hieu nang 10 lan goi REST vs GraphQL (id, title)";
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var minimalQuery = """
query {
  assignments {
    id
    title
  }
}
""";

    try
    {
        long restTotalBytes = 0;
        var restSw = Stopwatch.StartNew();
        for (int i = 0; i < 10; i++)
        {
            var resp = await http.GetAsync("/api/assignments");
            restTotalBytes += Encoding.UTF8.GetByteCount(await resp.Content.ReadAsStringAsync());
        }
        restSw.Stop();

        long gqlTotalBytes = 0;
        var gqlSw = Stopwatch.StartNew();
        for (int i = 0; i < 10; i++)
        {
            var resp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(minimalQuery));
            gqlTotalBytes += Encoding.UTF8.GetByteCount(await resp.Content.ReadAsStringAsync());
        }
        gqlSw.Stop();

        Console.WriteLine($"REST    (10 lan) : {restTotalBytes} byte | {restSw.Elapsed.TotalMilliseconds:F1} ms");
        Console.WriteLine($"GraphQL (10 lan) : {gqlTotalBytes} byte | {gqlSw.Elapsed.TotalMilliseconds:F1} ms");
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang khi do hieu nang: {ex.Message}");
        Console.WriteLine();
    }
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
