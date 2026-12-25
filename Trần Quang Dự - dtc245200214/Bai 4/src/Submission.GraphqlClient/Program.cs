using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };
var compactQuery = "query { assignments { id title isOpen } }";
var dashboardQuery = "query { assignments { id title dueDate submissionCount maxPoints } }";
var invalidQuery = "query { assignments { id score } }";
await SendAsync("Danh sach sinh vien", compactQuery);
await SendAsync("Bang dieu khien giang vien", dashboardQuery);
await SendAsync("Truy van loi", invalidQuery);

async Task SendAsync(string title, string query)
{
    Console.WriteLine($"\n=== {title} ===");
    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new { query });
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();
        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"Loi {(int)response.StatusCode}: {string.Join("; ", body?.Errors ?? [])}");
            return;
        }
        Console.WriteLine(JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException ex) { Console.WriteLine($"Loi ket noi: {ex.Message}"); }
}

sealed record GraphqlResponse(JsonElement? Data, string[]? Errors);
