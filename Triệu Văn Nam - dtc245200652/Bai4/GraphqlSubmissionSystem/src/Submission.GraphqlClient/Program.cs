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

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap (sinh vien)", compactQuery);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "BT1 - Truy van kem truong maxPoints", maxPointsQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

await CompareSinglePayloadBytesAsync(http, compactQuery);
await BenchmarkTenCallsAsync(http);

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine();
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
                : response.ReasonPhrase ?? "Khong ro loi";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errText}");
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Loi GraphQL: {string.Join("; ", body.Errors)}");
            if (body.Data is null) return;
        }

        var options = new JsonSerializerOptions { WriteIndented = true };
        Console.WriteLine(JsonSerializer.Serialize(body?.Data, options));
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang khi goi {http.BaseAddress}: {ex.Message}");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Loi doc phan hoi JSON: {ex.Message}");
    }
}

static async Task CompareSinglePayloadBytesAsync(HttpClient http, string compactQuery)
{
    Console.WriteLine();
    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("-------------------------------------------------");

    try
    {
        var restBytes = Encoding.UTF8.GetByteCount(await http.GetStringAsync("/api/assignments"));
        var gqlResp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlJson = await gqlResp.Content.ReadAsStringAsync();
        var gqlBytes = Encoding.UTF8.GetByteCount(gqlJson);

        var savedPercent = restBytes > 0 ? (1.0 - (double)gqlBytes / restBytes) * 100.0 : 0;
        Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                     : {savedPercent:F1}%");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the do kich thuoc vi loi mang: {ex.Message}");
    }
}

static async Task BenchmarkTenCallsAsync(HttpClient http)
{
    Console.WriteLine();
    Console.WriteLine("BT3 - Do hieu nang 10 lan goi (id, title)");
    Console.WriteLine("-----------------------------------------");

    const string twoFieldsQuery = "query { assignments { id title } }";

    try
    {
        long restTotalBytes = 0;
        var swRest = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            var body = await http.GetStringAsync("/api/assignments");
            restTotalBytes += Encoding.UTF8.GetByteCount(body);
        }
        swRest.Stop();

        long gqlTotalBytes = 0;
        var swGql = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            var resp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(twoFieldsQuery));
            var body = await resp.Content.ReadAsStringAsync();
            gqlTotalBytes += Encoding.UTF8.GetByteCount(body);
        }
        swGql.Stop();

        Console.WriteLine($"REST    GET  /api/assignments x10 : {restTotalBytes} byte | {swRest.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"GraphQL POST /graphql         x10 : {gqlTotalBytes} byte | {swGql.Elapsed.TotalMilliseconds:F2} ms");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the chay BT3 vi loi mang: {ex.Message}");
    }
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
