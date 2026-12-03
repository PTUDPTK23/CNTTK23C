using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Submission.GraphqlClient.DTOs;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var baseUrl = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
    ? args[0]
    : "http://localhost:5000";

using var http = new HttpClient
{
    BaseAddress = new Uri(baseUrl),
    Timeout = TimeSpan.FromSeconds(10)
};

var prettyJsonOptions = new JsonSerializerOptions
{
    WriteIndented = true
};

var studentQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

var lecturerQuery = """
query {
  assignments {
    id
    title
    dueDate
    submissionCount
    maxPoints
  }
}
""";

var maxPointsQuery = """
query {
  assignments {
    id
    title
    maxPoints
  }
}
""";

var invalidQuery = """
query {
  assignments {
    id
    title
    score
  }
}
""";

Console.WriteLine($"Dang ket noi EduSubmit GraphQL API tai: {http.BaseAddress}");

while (true)
{
    PrintMenu();
    Console.Write("Chon chuc nang: ");
    var choice = Console.ReadLine()?.Trim();

    if (choice is null or "0")
    {
        Console.WriteLine("Da thoat chuong trinh.");
        break;
    }

    Console.WriteLine();
    switch (choice)
    {
        case "1":
            await SendGraphqlQueryAsync(
                http,
                "1. Truy van danh sach bai tap sinh vien (id, title, isOpen)",
                studentQuery,
                prettyJsonOptions);
            break;

        case "2":
            await SendGraphqlQueryAsync(
                http,
                "2. Truy van bang dieu khien giang vien (id, title, dueDate, submissionCount, maxPoints)",
                lecturerQuery,
                prettyJsonOptions);
            break;

        case "3":
            await SendGraphqlQueryAsync(
                http,
                "3. Truy van kiem tra loi - truong khong ho tro (score)",
                invalidQuery,
                prettyJsonOptions);
            break;

        case "4":
            await CompareRestAndGraphqlAsync(http, studentQuery);
            break;

        case "5":
            await RunAllTestsAsync(
                http,
                studentQuery,
                lecturerQuery,
                maxPointsQuery,
                invalidQuery,
                prettyJsonOptions);
            break;

        default:
            Console.WriteLine("Lua chon khong hop le. Vui long chon tu 0 den 5.");
            break;
    }

    Console.WriteLine();
}

static void PrintMenu()
{
    Console.WriteLine("========== EDUSUBMIT GRAPHQL ==========");
    Console.WriteLine("1. Truy vấn danh sách bài tập sinh viên");
    Console.WriteLine("2. Truy vấn bảng điều khiển giảng viên");
    Console.WriteLine("3. Truy vấn kiểm tra lỗi");
    Console.WriteLine("4. So sánh REST và GraphQL");
    Console.WriteLine("5. Chạy toàn bộ kiểm thử");
    Console.WriteLine("0. Thoát");
    Console.WriteLine("=======================================");
}

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string title,
    string query,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        // Kiểm tra mã trạng thái HTTP và đọc errors trước khi dùng data.
        if (!response.IsSuccessStatusCode)
        {
            var errorMessage = body?.Errors is { Length: > 0 }
                ? string.Join(" | ", body.Errors)
                : response.ReasonPhrase ?? "Khong ro nguyen nhan";
            Console.WriteLine($"Loi HTTP {(int)response.StatusCode}: {errorMessage}");
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Loi GraphQL: {string.Join(" | ", body.Errors)}");
            return;
        }

        if (body?.Data is null)
        {
            Console.WriteLine("Phan hoi thanh cong nhung khong co du lieu.");
            return;
        }

        Console.WriteLine($"HTTP {(int)response.StatusCode} OK - JSON tra ve:");
        Console.WriteLine(JsonSerializer.Serialize(body.Data, jsonOptions));

        DisplayAssignmentsFromJsonElement(body.Data.Value);
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the ket noi toi API ({http.BaseAddress}): {ex.Message}");
    }
    catch (TaskCanceledException)
    {
        Console.WriteLine($"Yeu cau toi API ({http.BaseAddress}) bi qua thoi gian cho.");
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Phan hoi tu API khong dung dinh dang JSON: {ex.Message}");
    }
}

static void DisplayAssignmentsFromJsonElement(JsonElement data)
{
    if (!data.TryGetProperty("assignments", out var assignmentsElement) ||
        assignmentsElement.ValueKind != JsonValueKind.Array)
    {
        return;
    }

    Console.WriteLine("Doc dong bang JsonElement:");
    foreach (var item in assignmentsElement.EnumerateArray())
    {
        var parts = new List<string>();
        foreach (var prop in item.EnumerateObject())
        {
            parts.Add($"{prop.Name}={prop.Value}");
        }

        Console.WriteLine($"  - {string.Join(", ", parts)}");
    }
}

static async Task CompareRestAndGraphqlAsync(HttpClient http, string studentQuery)
{
    Console.WriteLine("4. So sanh dung luong phan hoi REST vs GraphQL (man hinh sinh vien)");
    Console.WriteLine("--------------------------------------------------------------------");

    try
    {
        using var restResponse = await http.GetAsync("/api/assignments");
        var restBytes = await restResponse.Content.ReadAsByteArrayAsync();

        if (!restResponse.IsSuccessStatusCode)
        {
            Console.WriteLine($"REST API tra loi HTTP {(int)restResponse.StatusCode}.");
            return;
        }

        using var graphqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(studentQuery));
        var graphqlBytes = await graphqlResponse.Content.ReadAsByteArrayAsync();

        if (!graphqlResponse.IsSuccessStatusCode)
        {
            Console.WriteLine($"GraphQL API tra loi HTTP {(int)graphqlResponse.StatusCode}.");
            return;
        }

        var restLength = restBytes.Length;
        var graphqlLength = graphqlBytes.Length;
        var savedBytes = restLength - graphqlLength;
        var reductionPercent = restLength > 0
            ? (double)savedBytes / restLength * 100.0
            : 0.0;

        Console.WriteLine($"REST    GET /api/assignments : {restLength} byte (du moi truong + submissions)");
        Console.WriteLine($"GraphQL POST /graphql        : {graphqlLength} byte (chi id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                    : {savedBytes} byte (giam {reductionPercent:F2}%)");
        Console.WriteLine("Ghi chu: So byte thuc te co the thay doi theo du lieu mau va cach tuan tu hoa JSON.");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the ket noi toi API ({http.BaseAddress}): {ex.Message}");
    }
    catch (TaskCanceledException)
    {
        Console.WriteLine($"Yeu cau toi API ({http.BaseAddress}) bi qua thoi gian cho.");
    }
}

static async Task RunAllTestsAsync(
    HttpClient http,
    string studentQuery,
    string lecturerQuery,
    string maxPointsQuery,
    string invalidQuery,
    JsonSerializerOptions jsonOptions)
{
    Console.WriteLine("=== CHAY TOAN BO KIEM THU EDUSUBMIT GRAPHQL ===");
    Console.WriteLine();

    await SendGraphqlQueryAsync(
        http,
        "[Ca 1] Truy van danh sach bai tap sinh vien",
        studentQuery,
        jsonOptions);
    Console.WriteLine();

    await SendGraphqlQueryAsync(
        http,
        "[Ca 2] Truy van bang dieu khien giang vien",
        lecturerQuery,
        jsonOptions);
    Console.WriteLine();

    await SendGraphqlQueryAsync(
        http,
        "[Ca 3 - BT1] Truy van truong maxPoints (id, title, maxPoints)",
        maxPointsQuery,
        jsonOptions);
    Console.WriteLine();

    await SendGraphqlQueryAsync(
        http,
        "[Ca 4] Truy van loi - truong khong ho tro (score)",
        invalidQuery,
        jsonOptions);
    Console.WriteLine();

    await CompareRestAndGraphqlAsync(http, studentQuery);
}
