using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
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

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap (sinh vien)", compactQuery, jsonOptions);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery, jsonOptions);
await SendGraphqlQueryAsync(http, "BT1 - Truy van them truong maxPoints", maxPointsQuery, jsonOptions);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery, jsonOptions);

await ComparePayloadBytesAsync(http, compactQuery);
await RunBenchmark10CallsAsync(http);

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string title,
    string query,
    JsonSerializerOptions jsonOptions)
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
                : "Khong co thong bao loi.";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
            Console.WriteLine();
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(body?.Data, jsonOptions));
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi: {ex.Message}");
        Console.WriteLine();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi khong mong doi: {ex.Message}");
        Console.WriteLine();
    }
}

static async Task ComparePayloadBytesAsync(HttpClient http, string compactQuery)
{
    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");

    try
    {
        var restJson = await http.GetStringAsync("/api/assignments");
        var restBytes = Encoding.UTF8.GetByteCount(restJson);

        var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlJson = await gqlResponse.Content.ReadAsStringAsync();
        var gqlBytes = Encoding.UTF8.GetByteCount(gqlJson);

        var savedPercent = restBytes > 0
            ? Math.Round((double)(restBytes - gqlBytes) / restBytes * 100, 1)
            : 0;

        Console.WriteLine($"REST    GET /api/assignments : {restBytes} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql        : {gqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                    : {savedPercent}%");
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the do byte do loi ket noi: {ex.Message}");
        Console.WriteLine();
    }
}

static async Task RunBenchmark10CallsAsync(HttpClient http)
{
    Console.WriteLine("BT3 - Do hieu nang 10 lan goi (id, title)");
    Console.WriteLine("-----------------------------------------");

    var bt3Query = """
    query {
      assignments {
        id
        title
      }
    }
    """;

    try
    {
        // Warmup 1 lan de tranh chi phi JIT/ket noi lan dau lam lech ket qua
        _ = await http.GetStringAsync("/api/assignments");
        _ = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(bt3Query));

        long totalRestBytes = 0;
        var swRest = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            var text = await http.GetStringAsync("/api/assignments");
            totalRestBytes += Encoding.UTF8.GetByteCount(text);
        }
        swRest.Stop();

        long totalGqlBytes = 0;
        var swGql = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            var resp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(bt3Query));
            var text = await resp.Content.ReadAsStringAsync();
            totalGqlBytes += Encoding.UTF8.GetByteCount(text);
        }
        swGql.Stop();

        Console.WriteLine($"REST GET /api/assignments (10 lan): {totalRestBytes} byte | {swRest.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"GraphQL POST /graphql     (10 lan): {totalGqlBytes} byte | {swGql.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the chay benchmark do loi ket noi: {ex.Message}");
        Console.WriteLine();
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
