using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:5200") };

var compactQuery = """
    { books { id title } }
    """;
var fullQuery = """
    { books { id title author year genre } }
    """;
var invalidQuery = """
    { books { id price } }
    """;

await SendQueryAsync(httpClient, "Truy van rut gon", compactQuery);
await SendQueryAsync(httpClient, "Truy van day du", fullQuery);
await SendQueryAsync(httpClient, "Truy van loi", invalidQuery);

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

sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
