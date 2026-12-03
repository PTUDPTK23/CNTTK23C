using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

// Man hinh 1: Danh sach gon cho sinh vien (3 truong)
var compactQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

// Man hinh 2: Bang dieu khien giang vien (gom truong tinh ra submissionCount)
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

// BT1: Truy van kiem tra truong maxPoints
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

// BT3: Truy van 2 truong de do hieu nang 10 lan goi
var benchmarkQuery = """
query {
  assignments {
    id
    title
  }
}
""";

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

try
{
    await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap (SV)", compactQuery, jsonOptions);
    await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien (GV)", dashboardQuery, jsonOptions);
    await SendGraphqlQueryAsync(http, "BT1 - Truy van truong maxPoints", maxPointsQuery, jsonOptions);
    await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery, jsonOptions);

    await CompareSingleCallPayloadAsync(http, compactQuery);
    await BenchmarkTenCallsAsync(http, benchmarkQuery);
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"Loi ket noi may chu ({baseUrl}): {ex.Message}");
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
        Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join("; ", body?.Errors ?? [])}");
        Console.WriteLine();
        return;
    }

    Console.WriteLine(JsonSerializer.Serialize(body?.Data, jsonOptions));
    Console.WriteLine();
}

static async Task CompareSingleCallPayloadAsync(HttpClient http, string compactQuery)
{
    var restBytes = await http.GetByteArrayAsync("/api/assignments");
    var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
    var gqlBytes = await gqlResponse.Content.ReadAsByteArrayAsync();

    var reduction = restBytes.Length > 0
        ? (1.0 - (double)gqlBytes.Length / restBytes.Length) * 100.0
        : 0.0;

    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");
    Console.WriteLine($"REST    GET  /api/assignments : {restBytes.Length} byte (du moi truong)");
    Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes.Length} byte (id, title, isOpen)");
    Console.WriteLine($"Giam dung luong               : {reduction:F1}%");
    Console.WriteLine();
}

static async Task BenchmarkTenCallsAsync(HttpClient http, string benchmarkQuery)
{
    const int iterations = 10;

    long restTotalBytes = 0;
    var restWatch = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        var bytes = await http.GetByteArrayAsync("/api/assignments");
        restTotalBytes += bytes.Length;
    }
    restWatch.Stop();

    long gqlTotalBytes = 0;
    var gqlWatch = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        var res = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(benchmarkQuery));
        var bytes = await res.Content.ReadAsByteArrayAsync();
        gqlTotalBytes += bytes.Length;
    }
    gqlWatch.Stop();

    Console.WriteLine("BT3 - Do hieu nang 10 lan goi (id, title)");
    Console.WriteLine("-----------------------------------------");
    Console.WriteLine($"REST    GET  /api/assignments : {restTotalBytes} byte | {restWatch.Elapsed.TotalMilliseconds:F2} ms");
    Console.WriteLine($"GraphQL POST /graphql         : {gqlTotalBytes} byte | {gqlWatch.Elapsed.TotalMilliseconds:F2} ms");
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
