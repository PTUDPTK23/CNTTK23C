using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

// Màn hình 1: Danh sách gọn cho sinh viên
var compactQuery = """
    query {
      assignments {
        id
        title
        isOpen
      }
    }
    """;

// Màn hình 2: Bảng điều khiển giảng viên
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

// BT1: Truy vấn có trường maxPoints
var maxPointsQuery = """
    query {
      assignments {
        id
        title
        maxPoints
      }
    }
    """;

// Truy vấn lỗi: yêu cầu trường không có trong lược đồ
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
await SendGraphqlQueryAsync(http, "Truy van BT1 - co truong maxPoints", maxPointsQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

await ComparePayloadSizeAsync(http, compactQuery);

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine();
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            var errMsg = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : response.ReasonPhrase;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errMsg}");
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi ket noi: {ex.Message}");
    }
}

static async Task ComparePayloadSizeAsync(HttpClient http, string compactQuery)
{
    Console.WriteLine();
    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");

    try
    {
        var restJson = await http.GetStringAsync("/api/assignments");
        var restBytes = Encoding.UTF8.GetByteCount(restJson);

        var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlJson = await gqlResponse.Content.ReadAsStringAsync();
        var gqlBytes = Encoding.UTF8.GetByteCount(gqlJson);

        var savedPercent = restBytes > 0
            ? Math.Round((restBytes - gqlBytes) * 100.0 / restBytes, 1)
            : 0;

        Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                     : {savedPercent}%");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the do kich thuoc do loi ket noi: {ex.Message}");
    }
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
