
using System.Net.Http.Json;
using System.Text.Json;

var http = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5200")
};

// Truy vấn 1: Chỉ lấy ID và tiêu đề
var compactQuery = """
query {
    books {
        id
        title
    }
}
""";

// Truy vấn 2: Lấy đầy đủ thông tin sách
var fullQuery = """
query {
    books {
        id
        title
        author
        year
        genre
    }
}
""";

// Truy vấn 3: Có trường price không được hỗ trợ
var invalidQuery = """
query {
    books {
        id
        title
        price
    }
}
""";

// Gửi lần lượt 3 truy vấn
await SendQueryAsync(http, "compactQuery", compactQuery);
await SendQueryAsync(http, "fullQuery", fullQuery);
await SendQueryAsync(http, "invalidQuery", invalidQuery);

// Hàm gửi truy vấn đến API
static async Task SendQueryAsync(
    HttpClient http,
    string title,
    string query)
{
    Console.WriteLine($"\n===== {title} =====");

    var response = await http.PostAsJsonAsync(
        "/graphql",
        new GraphqlRequest(query)
    );

    var body = await response.Content
        .ReadFromJsonAsync<GraphqlResponse>();

    // Kiểm tra trạng thái HTTP trước khi đọc Data
    if (!response.IsSuccessStatusCode)
    {
        Console.WriteLine(
            $"Loi {(int)response.StatusCode}: " +
            string.Join(", ", body?.Errors ?? [])
        );

        return;
    }

    // In dữ liệu JSON
    Console.WriteLine(
        JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions
            {
                WriteIndented = true
            }
        )
    );
}

// Kiểu dữ liệu gửi lên API
record GraphqlRequest(string Query);

// Kiểu dữ liệu nhận phản hồi từ API
record GraphqlResponse(JsonElement? Data, string[]? Errors);
