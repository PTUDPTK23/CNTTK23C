using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:5000") };

var compactQuery = """
    query { assignments { id title isOpen } }
    """;
var dashboardQuery = """
    query { assignments { id title dueDate submissionCount maxPoints } }
    """;
var invalidQuery = """
    query { assignments { id score } }
    """;

await SendQueryAsync(httpClient, "Danh sach cho sinh vien", compactQuery);
await SendQueryAsync(httpClient, "Bang dieu khien giang vien", dashboardQuery);
await SendQueryAsync(httpClient, "Truy van loi", invalidQuery);
await CompareResponseSizesAsync(httpClient, compactQuery);

static async Task SendQueryAsync(HttpClient client, string label, string query)
{
    using var response = await client.PostAsJsonAsync("/graphql", new { query });
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    Console.WriteLine($"{label} - HTTP {(int)response.StatusCode} {response.StatusCode}");
    if (response.IsSuccessStatusCode)
    {
        JsonElement? data = body?.Data;
        Console.WriteLine(data?.GetRawText() ?? "Khong co du lieu.");
        return;
    }

    if (response.StatusCode == HttpStatusCode.BadRequest && body?.Errors is { Length: > 0 } errors)
    {
        Console.WriteLine($"Errors: {string.Join("; ", errors)}");
        return;
    }

    Console.WriteLine(await response.Content.ReadAsStringAsync());
}

static async Task CompareResponseSizesAsync(HttpClient client, string query)
{
    using var restResponse = await client.GetAsync("/api/assignments");
    restResponse.EnsureSuccessStatusCode();
    var restJson = await restResponse.Content.ReadAsStringAsync();

    using var graphqlResponse = await client.PostAsJsonAsync("/graphql", new { query });
    graphqlResponse.EnsureSuccessStatusCode();
    var graphqlJson = await graphqlResponse.Content.ReadAsStringAsync();

    var restBytes = Encoding.UTF8.GetByteCount(restJson);
    var graphqlBytes = Encoding.UTF8.GetByteCount(graphqlJson);

    Console.WriteLine();
    Console.WriteLine("So sanh kich thuoc response (UTF-8)");
    Console.WriteLine($"{"API",-12} | {"So byte",8}");
    Console.WriteLine($"{new string('-', 12)}-+-{new string('-', 8)}");
    Console.WriteLine($"{"REST",-12} | {restBytes,8}");
    Console.WriteLine($"{"GraphQL",-12} | {graphqlBytes,8}");
}

sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
