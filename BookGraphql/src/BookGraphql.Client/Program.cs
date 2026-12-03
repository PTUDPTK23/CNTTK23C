using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;

using var httpClient = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5200")
};

var queries = new (string Title, string Query)[]
{
    ("1) Truy van rut gon (id, title)", "{ books { id title } }"),
    ("2) Truy van day du 5 truong", "{ books { id title author year genre } }"),
    ("3) Truy van loi voi truong khong ho tro (price)", "{ books { id title price } }")
};

Console.WriteLine("=== BOOK GRAPHQL CLIENT (http://localhost:5200/graphql) ===");

foreach (var (title, query) in queries)
{
    await ExecuteAndPrintQueryAsync(httpClient, title, query);
    Console.WriteLine();
}

static async Task ExecuteAndPrintQueryAsync(HttpClient client, string label, string query)
{
    Console.WriteLine($"--- {label} ---");
    Console.WriteLine($"Query: {query}");

    try
    {
        using var response = await client.PostAsJsonAsync("/graphql", new { query });
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var rawJson = Encoding.UTF8.GetString(bytes);

        Console.WriteLine($"HTTP {(int)response.StatusCode} {response.StatusCode} | Payload: {bytes.Length} bytes");

        using var doc = JsonDocument.Parse(rawJson);
        JsonElement root = doc.RootElement;

        if (response.IsSuccessStatusCode
            && root.TryGetProperty("data", out var dataElement)
            && dataElement.ValueKind == JsonValueKind.Object
            && dataElement.TryGetProperty("books", out var booksElement)
            && booksElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var book in booksElement.EnumerateArray())
            {
                var fields = book.EnumerateObject()
                    .Select(prop => $"{prop.Name}={prop.Value}");
                Console.WriteLine($"  - {string.Join(" | ", fields)}");
            }
            return;
        }

        if (root.TryGetProperty("errors", out var errorsElement)
            && errorsElement.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("Phan hoi loi GraphQL (duoc xu ly an toan):");
            foreach (var error in errorsElement.EnumerateArray())
            {
                var message = error.TryGetProperty("message", out var msgProp)
                    ? msgProp.GetString()
                    : error.ToString();
                Console.WriteLine($"  [Error] {message}");
            }
            return;
        }

        Console.WriteLine($"Raw JSON: {rawJson}");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"[Connection Error] Khong ket noi duoc toi server: {ex.Message}");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[JSON Error] Phan hoi khong phai JSON hop le: {ex.Message}");
    }
}
