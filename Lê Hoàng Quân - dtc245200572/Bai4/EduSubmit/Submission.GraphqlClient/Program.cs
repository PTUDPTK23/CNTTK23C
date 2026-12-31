using System.Net.Http.Json;
using System.Text.Json;

using var httpClient = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5000")
};

var studentListQuery = """
    query {
      assignments {
        id
        title
        isOpen
      }
    }
    """;
var instructorDashboardQuery = """
    query {
      assignments {
        id
        title
        dueDate
        submissionCount
      }
    }
    """;
var invalidScoreQuery = """
    query {
      assignments {
        id
        title
        score
      }
    }
    """;

try
{
    Console.WriteLine("--- Danh sách bài tập sinh viên ---");
    await SendGraphqlAsync(httpClient, studentListQuery);

    Console.WriteLine("\n--- Bảng điều khiển giảng viên ---");
    await SendGraphqlAsync(httpClient, instructorDashboardQuery);

    Console.WriteLine("\n--- Truy vấn lỗi (score) ---");
    await SendGraphqlAsync(httpClient, invalidScoreQuery);

    Console.WriteLine("\n--- So sánh kích thước REST / GraphQL ---");
    await CompareResponseBytesAsync(httpClient, studentListQuery);
}
catch (HttpRequestException exception)
{
    Console.Error.WriteLine($"Không thể kết nối Submission.GraphqlApi: {exception.Message}");
    Environment.ExitCode = 1;
}

static async Task SendGraphqlAsync(HttpClient client, string query)
{
    using var response = await client.PostAsJsonAsync("/graphql", new { query });
    var body = await response.Content.ReadAsByteArrayAsync();
    using var document = JsonDocument.Parse(body);

    Console.WriteLine($"HTTP {(int)response.StatusCode} {response.StatusCode}");
    if (document.RootElement.TryGetProperty("data", out var data))
    {
        Console.WriteLine(data.GetRawText());
        return;
    }

    if (document.RootElement.TryGetProperty("errors", out var errors))
    {
        foreach (var error in errors.EnumerateArray())
        {
            Console.WriteLine(error.TryGetProperty("message", out var message)
                ? message.GetString()
                : error.GetRawText());
        }
    }
}

static async Task CompareResponseBytesAsync(HttpClient client, string query)
{
    using var restResponse = await client.GetAsync("/api/assignments");
    restResponse.EnsureSuccessStatusCode();
    var restBytes = await restResponse.Content.ReadAsByteArrayAsync();

    using var graphqlResponse = await client.PostAsJsonAsync("/graphql", new { query });
    graphqlResponse.EnsureSuccessStatusCode();
    var graphqlBytes = await graphqlResponse.Content.ReadAsByteArrayAsync();

    var savedBytes = restBytes.Length - graphqlBytes.Length;
    var savedPercent = restBytes.Length == 0 ? 0 : savedBytes * 100d / restBytes.Length;
    Console.WriteLine($"REST GET /api/assignments: {restBytes.Length} bytes");
    Console.WriteLine($"GraphQL (id, title, isOpen): {graphqlBytes.Length} bytes");
    Console.WriteLine($"Tiết kiệm: {savedBytes} bytes ({savedPercent:F2}%)");
}
