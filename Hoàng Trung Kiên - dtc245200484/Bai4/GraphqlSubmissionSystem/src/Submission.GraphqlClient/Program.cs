
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var apiUrl = "http://localhost:5000";

using var http = new HttpClient();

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

await SendGraphqlQueryAsync(
    http, apiUrl, "Truy van gon cho sinh vien", compactQuery);

await SendGraphqlQueryAsync(
    http, apiUrl, "Truy van bang dieu khien giang vien", dashboardQuery);

await SendGraphqlQueryAsync(
    http, apiUrl, "Truy van loi - truong khong ho tro", invalidQuery);

// So sanh kich thuoc phan hoi REST va GraphQL
Console.WriteLine("\n========== SO SANH REST VA GRAPHQL ==========");

var restResponse = await http.GetAsync($"{apiUrl}/api/assignments");
var restJson = await restResponse.Content.ReadAsStringAsync();

var graphqlResponse = await http.PostAsJsonAsync(
    $"{apiUrl}/graphql",
    new { query = compactQuery });

var graphqlJson = await graphqlResponse.Content.ReadAsStringAsync();

Console.WriteLine($"REST GET /api/assignments: {Encoding.UTF8.GetByteCount(restJson)} bytes");
Console.WriteLine($"GraphQL POST /graphql: {Encoding.UTF8.GetByteCount(graphqlJson)} bytes");

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string apiUrl,
    string title,
    string query)
{
    Console.WriteLine($"\n========== {title} ==========");

    try
    {
        var response = await http.PostAsJsonAsync(
            $"{apiUrl}/graphql",
            new { query });

        var json = await response.Content.ReadAsStringAsync();

        Console.WriteLine($"HTTP Status: {(int)response.StatusCode}");

        using var document = JsonDocument.Parse(json);

        if (!response.IsSuccessStatusCode ||
            document.RootElement.TryGetProperty("errors", out var errors))
        {
            if (document.RootElement.TryGetProperty("errors", out errors))
            {
                Console.WriteLine("GraphQL Errors:");
                Console.WriteLine(JsonSerializer.Serialize(
                    errors,
                    new JsonSerializerOptions { WriteIndented = true }));
            }
            else
            {
                Console.WriteLine(json);
            }

            return;
        }

        Console.WriteLine("Data:");
        Console.WriteLine(JsonSerializer.Serialize(
            document.RootElement.GetProperty("data"),
            new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi API: {ex.Message}");
    }
}
