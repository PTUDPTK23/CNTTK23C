using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;

var baseUrl = (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]) ? args[0] : "http://localhost:5200").TrimEnd('/');
using var http = new HttpClient
{
    BaseAddress = new Uri(baseUrl),
    Timeout = TimeSpan.FromSeconds(15)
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

if (!await SendQueryAsync(http, "Truy van rut gon - chi can id va title", compactQuery))
{
    return;
}

await SendQueryAsync(http, "Truy van day du - tat ca cac truong", fullQuery);
await SendQueryAsync(http, "Truy van loi - yeu cau truong khong ho tro", invalidQuery);

static async Task<bool> SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode || (body?.Errors is { Length: > 0 }))
        {
            var errorText = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : $"Ma trang thai {(int)response.StatusCode}";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errorText}");
            Console.WriteLine();
            return true;
        }

        Console.WriteLine(JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine();
        return true;
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the ket noi toi may chu tai {http.BaseAddress}: {ex.Message}");
        Console.WriteLine("Vui long kiem tra xem BookGraphql.Api da duoc khoi chay chua.");
        return false;
    }
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
