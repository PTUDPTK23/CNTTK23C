using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = (args.FirstOrDefault() ?? "http://localhost:5000").TrimEnd('/');
using var httpClient = new HttpClient { BaseAddress = new Uri(baseUrl) };

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true
};

Console.WriteLine($"EduSubmit GraphQL Client -> {baseUrl}");
Console.WriteLine(new string('=', 60));

const string compactQuery = "query { assignments { id title isOpen } }";
const string dashboardQuery = "query { assignments { id title dueDate submissionCount } }";
const string maxPointsQuery = "query { assignments { id title maxPoints } }";
const string invalidQuery = "query { assignments { id score } }";

await SendGraphqlQueryAsync(httpClient, "1. Compact Query (id, title, isOpen)", compactQuery, jsonOptions);
await SendGraphqlQueryAsync(httpClient, "2. Dashboard Query (id, title, dueDate, submissionCount)", dashboardQuery, jsonOptions);
await SendGraphqlQueryAsync(httpClient, "3. BT1 MaxPoints Query (id, title, maxPoints)", maxPointsQuery, jsonOptions);
await SendGraphqlQueryAsync(httpClient, "4. Invalid Field Query (id, score)", invalidQuery, jsonOptions);

await ComparePayloadSizeAsync(httpClient, compactQuery);

static async Task SendGraphqlQueryAsync(
    HttpClient httpClient,
    string label,
    string query,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine();
    Console.WriteLine($"[{label}]");
    Console.WriteLine($"Query: {query}");

    try
    {
        using var response = await httpClient.PostAsJsonAsync("/graphql", new { query });
        Console.WriteLine($"HTTP Status: {(int)response.StatusCode} {response.StatusCode}");

        var payload = await response.Content.ReadFromJsonAsync<GraphqlClientResponse>(jsonOptions);
        if (response.IsSuccessStatusCode && payload?.Data is not null)
        {
            Console.WriteLine("Data:");
            Console.WriteLine(JsonSerializer.Serialize(payload.Data.Value, jsonOptions));
        }
        else if (payload?.Errors is { Length: > 0 })
        {
            Console.WriteLine("Errors:");
            foreach (var error in payload.Errors)
            {
                Console.WriteLine($"  - {error}");
            }
        }
        else
        {
            var raw = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"Raw response: {raw}");
        }
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the ket noi toi server: {ex.Message}");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Loi phan tich JSON: {ex.Message}");
    }
}

static async Task ComparePayloadSizeAsync(HttpClient httpClient, string compactQuery)
{
    Console.WriteLine();
    Console.WriteLine(new string('=', 60));
    Console.WriteLine("[So sanh kich thuoc payload: REST vs GraphQL]");

    try
    {
        using var restResponse = await httpClient.GetAsync("/api/assignments");
        var restBody = await restResponse.Content.ReadAsStringAsync();
        var restBytes = Encoding.UTF8.GetByteCount(restBody);

        using var graphqlResponse = await httpClient.PostAsJsonAsync("/graphql", new { query = compactQuery });
        var graphqlBody = await graphqlResponse.Content.ReadAsStringAsync();
        var graphqlBytes = Encoding.UTF8.GetByteCount(graphqlBody);

        var savedPercent = restBytes > 0
            ? (double)(restBytes - graphqlBytes) / restBytes * 100.0
            : 0.0;

        Console.WriteLine($"REST GET /api/assignments : {restBytes} byte");
        Console.WriteLine($"GraphQL POST /graphql     : {graphqlBytes} byte");
        Console.WriteLine($"GraphQL nho hon REST      : {savedPercent:F2}% ({restBytes - graphqlBytes} byte)");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the ket noi toi server de so sanh kich thuoc: {ex.Message}");
    }
}

sealed record GraphqlClientResponse(JsonElement? Data, string[]? Errors);
