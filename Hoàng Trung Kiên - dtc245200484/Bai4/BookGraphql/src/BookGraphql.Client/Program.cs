
using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0
    ? args[0]
    : "http://localhost:5200";

using var http = new HttpClient
{
    BaseAddress = new Uri(baseUrl)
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
await SendQueryAsync(http, "Truy van truong khong ho tro", invalidQuery);

static async Task SendQueryAsync(
    HttpClient http,
    string title,
    string query)
{
    Console.WriteLine($"\n===== {title} =====");

    var response = await http.PostAsJsonAsync(
        "/graphql",
        new GraphqlRequest(query)
    );

    if (!response.IsSuccessStatusCode)
    {
        var errorBody = await response.Content.ReadAsStringAsync();

        Console.WriteLine($"Loi {(int)response.StatusCode}: {errorBody}");
        return;
    }

    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    Console.WriteLine(
        JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true }
        )
    );
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
