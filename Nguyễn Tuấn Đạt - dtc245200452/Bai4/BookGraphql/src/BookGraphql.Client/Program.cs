using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5200";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true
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

Console.WriteLine($"Target API: {baseUrl}");
Console.WriteLine();

await SendQueryAsync(http, "1. Compact query (id, title)", compactQuery, jsonOptions);
await SendQueryAsync(http, "2. Full query (id, title, author, year, genre)", fullQuery, jsonOptions);
await SendQueryAsync(http, "3. Invalid field query (id, price)", invalidQuery, jsonOptions);

static async Task SendQueryAsync(HttpClient http, string label, string query, JsonSerializerOptions jsonOptions)
{
    Console.WriteLine($"=== {label} ===");
    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var payload = await response.Content.ReadFromJsonAsync<GraphqlResponse>(jsonOptions);

        if (!response.IsSuccessStatusCode)
        {
            var errorText = payload?.Errors is { Length: > 0 }
                ? string.Join("; ", payload.Errors)
                : await response.Content.ReadAsStringAsync();
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errorText}");
        }
        else if (payload?.Data is not null)
        {
            Console.WriteLine(JsonSerializer.Serialize(payload.Data, jsonOptions));
        }
        else
        {
            Console.WriteLine("Khong co du lieu tra ve.");
        }
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi toi server ({http.BaseAddress}): {ex.Message}");
    }

    Console.WriteLine();
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
