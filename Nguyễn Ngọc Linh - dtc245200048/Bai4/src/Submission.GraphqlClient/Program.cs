using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

var studentQuery = """
    query {
      assignments {
        id
        title
        isOpen
      }
    }
    """;

var instructorQuery = """
    query {
      assignments {
        id
        title
        dueDate
        submissionCount
      }
    }
    """;

var invalidQuery = """
    query {
      assignments {
        id
        score
      }
    }
    """;

await SendQueryAsync(http, "Man hinh sinh vien (id, title, isOpen)", studentQuery);
await SendQueryAsync(http, "Man hinh giang vien (id, title, dueDate, submissionCount)", instructorQuery);
await SendQueryAsync(http, "Truy van loi yeu cau truong khong ho tro (score)", invalidQuery);

static async Task SendQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine($"=== {title} ===");
    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var rawText = await response.Content.ReadAsStringAsync();
        var byteCount = Encoding.UTF8.GetByteCount(rawText);
        var body = JsonSerializer.Deserialize<GraphqlResponse>(
            rawText,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Console.WriteLine($"HTTP {(int)response.StatusCode} | Kich thuoc phan hoi: {byteCount} bytes");

        if (!response.IsSuccessStatusCode)
        {
            var errText = body?.Errors is { Length: > 0 }
                ? string.Join(" | ", body.Errors)
                : rawText;
            Console.WriteLine($"Loi: {errText}\n");
            return;
        }

        var formatted = JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine($"{formatted}\n");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi goi API: {ex.Message}\n");
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);