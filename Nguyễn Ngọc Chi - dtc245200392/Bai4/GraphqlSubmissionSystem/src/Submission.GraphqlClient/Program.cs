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

try
{
    await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
    await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
    await SendGraphqlQueryAsync(http, "BT1 - Truy van them truong maxPoints", maxPointsQuery);
    await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

    await ComparePayloadSizesAsync(http, compactQuery);
    await Benchmark10CallsAsync(http);
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"Khong ket noi duoc toi may chu {baseUrl}: {ex.Message}");
}

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errorText = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : response.ReasonPhrase ?? "Loi khong xac dinh";
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errorText}");
        Console.WriteLine();
        return;
    }

    var json = JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true });
    Console.WriteLine(json);
    Console.WriteLine();
}

static async Task ComparePayloadSizesAsync(HttpClient http, string compactQuery)
{
    var restBytes = await http.GetByteArrayAsync("/api/assignments");

    using var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
    var gqlBytes = await gqlResponse.Content.ReadAsByteArrayAsync();

    var savedPercent = restBytes.Length > 0
        ? (1.0 - (double)gqlBytes.Length / restBytes.Length) * 100.0
        : 0.0;

    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("-------------------------------------------------");
    Console.WriteLine($"REST    GET  /api/assignments : {restBytes.Length} byte (du moi truong)");
    Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes.Length} byte (id, title, isOpen)");
    Console.WriteLine($"Tiet kiem                     : {savedPercent:F1}%");
    Console.WriteLine();
}

static async Task Benchmark10CallsAsync(HttpClient http)
{
    const int iterations = 10;
    var listQuery = "query { assignments { id title } }";

    var restSw = Stopwatch.StartNew();
    long restTotalBytes = 0;
    for (var i = 0; i < iterations; i++)
    {
        var bytes = await http.GetByteArrayAsync("/api/assignments");
        restTotalBytes += bytes.Length;
    }
    restSw.Stop();

    var gqlSw = Stopwatch.StartNew();
    long gqlTotalBytes = 0;
    for (var i = 0; i < iterations; i++)
    {
        using var resp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(listQuery));
        var bytes = await resp.Content.ReadAsByteArrayAsync();
        gqlTotalBytes += bytes.Length;
    }
    gqlSw.Stop();

    Console.WriteLine("BT3 - Do hieu nang 10 lan goi (id, title)");
    Console.WriteLine("----------------------------------------");
    Console.WriteLine($"REST    GET  /api/assignments : {restTotalBytes} byte | {restSw.Elapsed.TotalMilliseconds:F2} ms");
    Console.WriteLine($"GraphQL POST /graphql         : {gqlTotalBytes} byte | {gqlSw.Elapsed.TotalMilliseconds:F2} ms");
    Console.WriteLine();
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
