using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5200";
using var http = new HttpClient
{
    BaseAddress = new Uri($"{baseUrl.TrimEnd('/')}/")
};

var compactQuery = """
    query {
      books {
        id
        title
      }
    }
    """;

var fullQuery = """
    query {
      books {
        id
        title
        author
        year
        genre
      }
    }
    """;

var invalidQuery = """
    query {
      books {
        id
        title
        price
      }
    }
    """;

await SendQueryAsync(http, "Truy van rut gon", compactQuery);
await SendQueryAsync(http, "Truy van day du", fullQuery);
await SendQueryAsync(http, "Truy van loi", invalidQuery);

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    using var response = await http.PostAsJsonAsync("graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join("; ", body?.Errors ?? ["Khong doc duoc loi tu may chu."])}");
        return;
    }

    Console.WriteLine(body?.Data?.GetRawText() ?? "Khong co data trong phan hoi.");
}

sealed record GraphqlRequest(string Query);
sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
