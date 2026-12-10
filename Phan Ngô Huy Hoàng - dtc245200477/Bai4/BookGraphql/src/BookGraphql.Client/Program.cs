using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5200";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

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

try
{
    await SendQueryAsync(http, "Truy van rut gon - chi can id va title", compactQuery);
    await SendQueryAsync(http, "Truy van day du - tat ca cac truong", fullQuery);
    await SendQueryAsync(http, "Truy van loi - yeu cau truong khong ho tro", invalidQuery);
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"Khong ket noi duoc toi may chu {baseUrl}: {ex.Message}");
}

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errorMessage = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : response.ReasonPhrase;
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errorMessage}");
        Console.WriteLine();
        return;
    }

    var json = JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions
    {
        WriteIndented = true
    });
    Console.WriteLine(json);
    Console.WriteLine();
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
