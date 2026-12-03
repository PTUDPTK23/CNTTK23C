using System.Net.Http.Json;
using System.Text.Json;

// Dùng: dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";

if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
{
    Console.WriteLine($"Dia chi may chu khong hop le: {baseUrl}");
    Environment.ExitCode = 1;
    return;
}

using var http = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(10) };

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

try
{
    // B6: hai màn hình + một truy vấn lỗi, cùng POST /graphql
    await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
    await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
    await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

    // B7: đo byte REST và GraphQL cho màn hình danh sách
    var restResponse = await http.GetAsync("/api/assignments");
    var gqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));

    if (!restResponse.IsSuccessStatusCode || !gqlResponse.IsSuccessStatusCode)
    {
        Console.WriteLine(
            $"Khong do duoc kich thuoc: REST tra {(int)restResponse.StatusCode}, GraphQL tra {(int)gqlResponse.StatusCode}.");
        Environment.ExitCode = 1;
        return;
    }

    var restBytes = (await restResponse.Content.ReadAsByteArrayAsync()).Length;
    var gqlBytes = (await gqlResponse.Content.ReadAsByteArrayAsync()).Length;

    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
    Console.WriteLine($"GraphQL POST /graphql         : {gqlBytes} byte (id, title, isOpen)");
    Console.WriteLine($"GraphQL nhe hon {100.0 * (restBytes - gqlBytes) / restBytes:F0}%");
}
catch (HttpRequestException ex)
{
    // Lỗi mạng: máy chủ chưa chạy, sai cổng
    Console.WriteLine($"Khong ket noi duoc may chu: {ex.Message}");
    Environment.ExitCode = 1;
}
catch (TaskCanceledException)
{
    // Máy chủ không trả lời kịp trong 10 giây
    Console.WriteLine("Het thoi gian cho phan hoi tu may chu (timeout 10 giay).");
    Environment.ExitCode = 1;
}

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));

    GraphqlResponse? body = null;
    try
    {
        body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();
    }
    catch (JsonException)
    {
        // Thân rỗng hoặc không phải JSON (ví dụ 405, 415): body giữ null, xử lý bên dưới
    }

    // Đọc mã trạng thái trước, rồi errors, rồi mới dùng data
    if (!response.IsSuccessStatusCode)
    {
        var msg = body?.Errors is { Length: > 0 } e ? string.Join("; ", e) : "(khong co noi dung loi)";
        Console.WriteLine($"Loi {(int)response.StatusCode}: {msg}");
        Console.WriteLine();
        return;
    }

    if (body?.Data is null)
    {
        Console.WriteLine("(phan hoi 200 nhung khong co data)");
        Console.WriteLine();
        return;
    }

    Console.WriteLine(JsonSerializer.Serialize(body.Data, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine();
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
