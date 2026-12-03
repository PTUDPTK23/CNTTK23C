using System.Net.Http.Json;
using System.Text.Json;

using var httpClient = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5200")
};

var queries = new (string Name, string Query)[]
{
    ("Danh sách rút gọn", """
        {
          books {
            id
            title
          }
        }
        """),
    ("Đầy đủ thông tin", """
        {
          books {
            id
            title
            author
            year
            genre
          }
        }
        """),
    ("Truy vấn lỗi", """
        {
          books {
            id
            title
            price
          }
        }
        """)
};

foreach (var (name, query) in queries)
{
    Console.WriteLine($"\n--- {name} ---");
    try
    {
        using var response = await httpClient.PostAsJsonAsync("/graphql", new { query });
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        PrintResponse(response, document.RootElement);
    }
    catch (HttpRequestException exception)
    {
        Console.Error.WriteLine($"Không thể kết nối BookGraphql.Api: {exception.Message}");
        Environment.ExitCode = 1;
    }
}

static void PrintResponse(HttpResponseMessage response, JsonElement root)
{
    Console.WriteLine($"HTTP {(int)response.StatusCode} {response.StatusCode}");
    if (root.TryGetProperty("data", out var data))
    {
        Console.WriteLine(data.GetRawText());
        return;
    }

    if (root.TryGetProperty("errors", out var errors))
    {
        foreach (var error in errors.EnumerateArray())
        {
            Console.WriteLine(error.TryGetProperty("message", out var message)
                ? message.GetString()
                : error.GetRawText());
        }
    }
}
