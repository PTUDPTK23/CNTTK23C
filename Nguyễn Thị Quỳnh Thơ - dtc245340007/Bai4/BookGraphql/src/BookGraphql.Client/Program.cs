using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5200";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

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

await SendQueryAsync(http, "Truy van rut gon - chi can id va title", compactQuery, jsonOptions);
await SendQueryAsync(http, "Truy van day du - tat ca cac truong", fullQuery, jsonOptions);
await SendQueryAsync(http, "Truy van loi - yeu cau truong khong ho tro", invalidQuery, jsonOptions);

static async Task SendQueryAsync(
    HttpClient http,
    string title,
    string query,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            var errors = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : "Khong co thong bao loi.";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
            Console.WriteLine();
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(body?.Data, jsonOptions));
        Console.WriteLine();
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi: {ex.Message}");
        Console.WriteLine();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi khong mong doi: {ex.Message}");
        Console.WriteLine();
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
