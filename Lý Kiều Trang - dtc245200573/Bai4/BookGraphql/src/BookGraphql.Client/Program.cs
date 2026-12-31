using System.Net.Http.Json;
using System.Text.Json;

using var http = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5200")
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
        price
      }
    }
    """;

await SendQueryAsync(http, "1. Truy van rut gon (compactQuery)", compactQuery);
await SendQueryAsync(http, "2. Truy van day du (fullQuery)", fullQuery);
await SendQueryAsync(http, "3. Truy van loi truong la (invalidQuery)", invalidQuery);

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine($"\n=== {title} ===");

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errorMsg = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : "Loi khong xac dinh";
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errorMsg}");
        return;
    }

    var json = JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true });
    Console.WriteLine(json);
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);