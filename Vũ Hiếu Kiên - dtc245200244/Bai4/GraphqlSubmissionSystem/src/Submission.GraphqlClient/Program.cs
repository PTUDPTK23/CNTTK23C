using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var apiBaseUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(apiBaseUrl) };

// Man hinh 1: Danh sach bai tap cho sinh vien
var compactQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

// Man hinh 2: Bang dieu khien giang vien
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

// BT1: Truy van bo sung truong maxPoints
var maxPointsQuery = """
query {
  assignments {
    id
    title
    maxPoints
  }
}
""";

// Truy van loi: yeu cau truong khong co trong luoc do
var invalidQuery = """
query {
  assignments {
    id
    score
  }
}
""";

await SendGraphqlQueryAsync(http, "1. Truy van gon cho danh sach bai tap (sinh vien)", compactQuery);
await SendGraphqlQueryAsync(http, "2. Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "3. BT1 - Truy van kem truong maxPoints", maxPointsQuery);
await SendGraphqlQueryAsync(http, "4. Truy van loi - truong khong ho tro (score)", invalidQuery);

await ComparePayloadSizeAsync(http, compactQuery);
await RunBt3BenchmarkAsync(http);

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine();
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));
    Console.WriteLine(query);

    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join(", ", body?.Errors ?? [])}");
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Loi GraphQL: {string.Join(", ", body.Errors)}");
            return;
        }

        var formattedJson = JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true });

        Console.WriteLine(formattedJson);
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang (HttpRequestException): {ex.Message}");
    }
}

static async Task ComparePayloadSizeAsync(HttpClient http, string compactQuery)
{
    Console.WriteLine();
    Console.WriteLine("5. So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("----------------------------------------------------");

    try
    {
        var restRaw = await http.GetStringAsync("/api/assignments");
        var restBytes = Encoding.UTF8.GetByteCount(restRaw);

        var gqlResp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlRaw = await gqlResp.Content.ReadAsStringAsync();
        var gqlBytes = Encoding.UTF8.GetByteCount(gqlRaw);

        var savedPercent = restBytes > 0 ? (restBytes - gqlBytes) * 100.0 / restBytes : 0;

        Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong + submissions)");
        Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (chi id, title, isOpen)");
        Console.WriteLine($"Tiet kiem bang thong          : {savedPercent:F1}% ({restBytes - gqlBytes} byte)");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the do kich thuoc (HttpRequestException): {ex.Message}");
    }
}

static async Task RunBt3BenchmarkAsync(HttpClient http)
{
    const int iterations = 10;
    const string bt3Query = "query { assignments { id title } }";

    Console.WriteLine();
    Console.WriteLine("6. BT3 - Do hieu nang 10 lan goi REST vs GraphQL (id, title)");
    Console.WriteLine("------------------------------------------------------------");

    try
    {
        // Warm-up de JIT va ket noi HTTP on dinh truoc khi bam gio
        _ = await http.GetStringAsync("/api/assignments");
        var warmupResp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(bt3Query));
        _ = await warmupResp.Content.ReadAsStringAsync();

        long totalRestBytes = 0;
        var swRest = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var payload = await http.GetStringAsync("/api/assignments");
            totalRestBytes += Encoding.UTF8.GetByteCount(payload);
        }
        swRest.Stop();

        long totalGqlBytes = 0;
        var swGql = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var resp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(bt3Query));
            var payload = await resp.Content.ReadAsStringAsync();
            totalGqlBytes += Encoding.UTF8.GetByteCount(payload);
        }
        swGql.Stop();

        Console.WriteLine($"REST    GET  /api/assignments x {iterations}: {totalRestBytes} byte | {swRest.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"GraphQL POST /graphql         x {iterations}: {totalGqlBytes} byte | {swGql.Elapsed.TotalMilliseconds:F2} ms");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the do hieu nang BT3 (HttpRequestException): {ex.Message}");
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
