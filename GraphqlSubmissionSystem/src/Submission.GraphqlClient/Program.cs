using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;

using var httpClient = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5000")
};

const string studentListQuery = "{ assignments { id title isOpen maxPoints } }";
const string lecturerDashboardQuery = "{ assignments { id title dueDate submissionCount } }";
const string invalidFieldQuery = "{ assignments { id score } }";

Console.WriteLine("=== EDUSUBMIT GRAPHQL CLIENT (http://localhost:5000) ===");

var studentGraphqlBytes = await ExecuteGraphqlScenarioAsync(
    httpClient,
    "1) Man hinh danh sach sinh vien (id, title, isOpen, maxPoints)",
    studentListQuery);

var lecturerGraphqlBytes = await ExecuteGraphqlScenarioAsync(
    httpClient,
    "2) Bang dieu khien giang vien (id, title, dueDate, submissionCount)",
    lecturerDashboardQuery);

await ExecuteGraphqlScenarioAsync(
    httpClient,
    "3) Truy van loi voi truong khong ho tro (id, score)",
    invalidFieldQuery);

await CompareRestVsGraphqlPayloadAsync(httpClient, studentListQuery, studentGraphqlBytes, lecturerGraphqlBytes);

static async Task<int> ExecuteGraphqlScenarioAsync(HttpClient client, string label, string query)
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
            && dataElement.TryGetProperty("assignments", out var assignmentsElement)
            && assignmentsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var assignment in assignmentsElement.EnumerateArray())
            {
                var fields = assignment.EnumerateObject()
                    .Select(prop => $"{prop.Name}={prop.Value}");
                Console.WriteLine($"  - {string.Join(" | ", fields)}");
            }

            Console.WriteLine();
            return bytes.Length;
        }

        if (root.TryGetProperty("errors", out var errorsElement)
            && errorsElement.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("Phan hoi loi GraphQL (da bat an toan):");
            foreach (var error in errorsElement.EnumerateArray())
            {
                var message = error.TryGetProperty("message", out var msgProp)
                    ? msgProp.GetString()
                    : error.ToString();
                Console.WriteLine($"  [Error] {message}");
            }

            Console.WriteLine();
            return bytes.Length;
        }

        Console.WriteLine($"Raw JSON: {rawJson}");
        Console.WriteLine();
        return bytes.Length;
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"[Connection Error] Khong ket noi duoc toi server: {ex.Message}");
        Console.WriteLine();
        return 0;
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[JSON Error] Phan hoi khong phai JSON hop le: {ex.Message}");
        Console.WriteLine();
        return 0;
    }
}

static async Task CompareRestVsGraphqlPayloadAsync(
    HttpClient client,
    string compactQuery,
    int studentGraphqlBytes,
    int lecturerGraphqlBytes)
{
    Console.WriteLine("--- 4) Do kich thuoc payload thuc te: REST vs GraphQL ---");

    try
    {
        using var restResponse = await client.GetAsync("/api/assignments");
        var restBytes = await restResponse.Content.ReadAsByteArrayAsync();
        int restSize = restBytes.Length;

        if (studentGraphqlBytes <= 0)
        {
            using var gqlResponse = await client.PostAsJsonAsync("/graphql", new { query = compactQuery });
            studentGraphqlBytes = (await gqlResponse.Content.ReadAsByteArrayAsync()).Length;
        }

        int savedBytes = restSize - studentGraphqlBytes;
        double reductionPercent = restSize > 0 ? (savedBytes * 100.0 / restSize) : 0;

        Console.WriteLine($"REST (GET /api/assignments - day du tat ca truong): {restSize} bytes");
        Console.WriteLine($"GraphQL SV (POST /graphql - truy van gon)        : {studentGraphqlBytes} bytes");
        if (lecturerGraphqlBytes > 0)
        {
            double lecturerReduction = restSize > 0 ? ((restSize - lecturerGraphqlBytes) * 100.0 / restSize) : 0;
            Console.WriteLine($"GraphQL GV (POST /graphql - bang dieu khien)    : {lecturerGraphqlBytes} bytes (giam {lecturerReduction:F2}%)");
        }
        Console.WriteLine($"Chenh lech (REST - GraphQL SV)                    : {savedBytes} bytes (giam {reductionPercent:F2}%)");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"[Connection Error] Khong the do REST vs GraphQL khi server tat: {ex.Message}");
    }
}
