using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

// Màn hình 1: danh sách gọn cho sinh viên
var compactQuery = """
    query {
      assignments {
        id
        title
        isOpen
      }
    }
    """;

// Màn hình 2: bảng điều khiển giảng viên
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

// Truy vấn lỗi: trường không hỗ trợ
var invalidQuery = """
    query {
      assignments {
        id
        score
      }
    }
    """;

// BT1: trường maxPoints
var maxPointsQuery = """
    query {
      assignments {
        id
        title
        maxPoints
      }
    }
    """;

try
{
    await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
    await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
    await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);
    await SendGraphqlQueryAsync(http, "BT1 - truong maxPoints", maxPointsQuery);

    // Bước 7: đo byte REST và GraphQL cho màn hình danh sách
    var restBytes = (await http.GetByteArrayAsync("/api/assignments")).Length;
    var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
    var gqlBytes = (await gqlResponse.Content.ReadAsByteArrayAsync()).Length;

    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
    Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (id, title, isOpen)");
    Console.WriteLine($"GraphQL nhe hon REST khoang {100 - gqlBytes * 100 / restBytes}%");
}
catch (HttpRequestException ex)
{
    // máy khách không sập khi máy chủ tắt
    Console.WriteLine($"Khong ket noi duoc may chu {baseUrl}: {ex.Message}");
}

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    // Đọc lỗi/mã trạng thái trước, rồi mới đọc data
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
