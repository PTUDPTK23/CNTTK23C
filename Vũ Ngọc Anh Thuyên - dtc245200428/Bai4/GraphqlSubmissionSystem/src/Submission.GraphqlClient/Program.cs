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

record GraphqlRequest(string Query);

record GraphqlClientResponse(JsonElement? Data, string[]? Errors);
