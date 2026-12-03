using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;

var baseUrl = (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]) ? args[0] : "http://localhost:5000").TrimEnd('/');
using var http = new HttpClient
{
    BaseAddress = new Uri(baseUrl),
    Timeout = TimeSpan.FromSeconds(15)
};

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

var maxPointsQuery = """
query {
  assignments {
    id
    title
    maxPoints
  }
}
""";

var nestedQuery = """
query {
  assignments {
    title
    submissions {
      studentCode
      status
    }
  }
}
""";

var idTitleQuery = """
query {
  assignments {
    id
    title
  }
}
""";

Console.WriteLine($"Ket noi toi API: {baseUrl}");
Console.WriteLine();

if (!await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach sinh vien", compactQuery))
{
    return;
}

await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);
await SendGraphqlQueryAsync(http, "Truy van BT1 - co truong maxPoints", maxPointsQuery);
await SendGraphqlQueryAsync(http, "Truy van BT2 - long submissions", nestedQuery);

await MeasureRestVsGraphqlAsync(http, compactQuery, idTitleQuery);

static async Task<bool> SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        using var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
        var body = await response.Content.ReadFromJsonAsync<GraphqlClientResponse>();

        // Kiểm tra mã trạng thái HTTP và mảng errors trước khi đọc data.
        if (!response.IsSuccessStatusCode || (body?.Errors is { Length: > 0 }))
        {
            var errorText = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : $"Ma trang thai {(int)response.StatusCode} ({response.StatusCode})";
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errorText}");
            Console.WriteLine();
            return true;
        }

        var formatted = JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine(formatted);
        Console.WriteLine();
        return true;
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong the ket noi toi may chu tai {http.BaseAddress}: {ex.Message}");
        Console.WriteLine("Vui long kiem tra xem Submission.GraphqlApi da duoc khoi chay chua.");
        return false;
    }
}

static async Task MeasureRestVsGraphqlAsync(HttpClient http, string compactQuery, string idTitleQuery)
{
    try
    {
        // 1. So sánh 1 lần gọi cho màn hình danh sách sinh viên (id, title, isOpen).
        using var singleRestRes = await http.GetAsync("/api/assignments");
        var singleRestBytes = (await singleRestRes.Content.ReadAsByteArrayAsync()).Length;

        using var singleGqlRes = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var singleGqlBytes = (await singleGqlRes.Content.ReadAsByteArrayAsync()).Length;

        var singleReduction = singleRestBytes > 0
            ? (1.0 - (double)singleGqlBytes / singleRestBytes) * 100.0
            : 0.0;

        Console.WriteLine("So sanh kich thuoc phan hoi 1 lan cho man hinh danh sach sinh vien");
        Console.WriteLine("--------------------------------------------------------------------");
        Console.WriteLine($"REST    GET  /api/assignments : {singleRestBytes} byte (du 7 truong)");
        Console.WriteLine($"GraphQL POST /graphql         : {singleGqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Muc giam dung luong           : {singleReduction:F1}%");
        Console.WriteLine();

        // 2. Bài tập BT3: Đo 10 lần gọi liên tiếp REST và GraphQL (chỉ lấy id, title).
        const int iterations = 10;
        long totalRestBytes = 0;
        var restSw = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            using var res = await http.GetAsync("/api/assignments");
            totalRestBytes += (await res.Content.ReadAsByteArrayAsync()).Length;
        }
        restSw.Stop();

        long totalGqlBytes = 0;
        var gqlSw = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            using var res = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(idTitleQuery));
            totalGqlBytes += (await res.Content.ReadAsByteArrayAsync()).Length;
        }
        gqlSw.Stop();

        var batchReduction = totalRestBytes > 0
            ? (1.0 - (double)totalGqlBytes / totalRestBytes) * 100.0
            : 0.0;

        Console.WriteLine("BT3 - Do hieu nang 10 lan goi (chi lay id, title)");
        Console.WriteLine("-------------------------------------------------");
        Console.WriteLine($"{"Phuong thuc",-28} | {"Tong byte",10} | {"Byte/lan",9} | {"Thoi gian (ms)",14}");
        Console.WriteLine(new string('-', 70));
        Console.WriteLine($"{"REST GET /api/assignments",-28} | {totalRestBytes,10} | {totalRestBytes / (double)iterations,9:F1} | {restSw.Elapsed.TotalMilliseconds,14:F2}");
        Console.WriteLine($"{"GraphQL POST /graphql",-28} | {totalGqlBytes,10} | {totalGqlBytes / (double)iterations,9:F1} | {gqlSw.Elapsed.TotalMilliseconds,14:F2}");
        Console.WriteLine($"Muc giam dung luong (10 lan): {batchReduction:F1}%");
        Console.WriteLine();
        Console.WriteLine("Giai thich: GraphQL it byte hon vi chi tra id va title (bo description, dueDate, isOpen, submissions, maxPoints).");
        Console.WriteLine("Tuy nhien tren cung may (localhost) khong co do tre mang, thoi gian xu ly co the tuong duong hoac cham hon nhe");
        Console.WriteLine("do may chu phai phan tich truy van bang Regex va dong goi Dictionary<string, object?> dong.");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi khi do dung luong REST/GraphQL: {ex.Message}");
    }
}

record GraphqlRequest(string Query);

record GraphqlClientResponse(JsonElement? Data, string[]? Errors);
