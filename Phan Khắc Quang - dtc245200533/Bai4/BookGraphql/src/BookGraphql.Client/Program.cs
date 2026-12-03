using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5200";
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
    price
  }
}
""";

await SendQueryAsync(http, "Truy van rut gon - chi can id va title", compactQuery);
await SendQueryAsync(http, "Truy van day du - tat ca cac truong", fullQuery);
await SendQueryAsync(http, "Truy van loi - yeu cau truong khong ho tro", invalidQuery);

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var rawBody = await response.Content.ReadAsStringAsync();
        GraphqlResponse? body = null;
        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            try
            {
                body = JsonSerializer.Deserialize<GraphqlResponse>(
                    rawBody,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException)
            {
                // Non-JSON response body
            }
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : string.IsNullOrWhiteSpace(rawBody) ? response.ReasonPhrase : rawBody;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errorMessage}");
            Console.WriteLine();
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Errors: {string.Join("; ", body.Errors)}");
        }

        var formatted = JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine(formatted);
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang khi goi may chu: {ex.Message}");
        Console.WriteLine();
    }
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
