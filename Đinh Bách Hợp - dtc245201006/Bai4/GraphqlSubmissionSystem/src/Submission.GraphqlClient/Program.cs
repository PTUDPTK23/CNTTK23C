using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

var compactQuery = """
    query {
      assignments {
        id
        title
        isOpen
      }
    }
    """;

var dashboardQuery = """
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

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join("; ", body?.Errors ?? [])}");
        Console.WriteLine();
        return;
    }

    Console.WriteLine(JsonSerializer.Serialize(body?.Data,
        new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine();
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);