using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
    ? args[0]
    : "http://localhost:5000";

using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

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

var bt1Query = """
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
    score
  }
}
""";

await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap", compactQuery);
await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "BT1 - Truy van kem truong maxPoints", bt1Query);
await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);
await CompareResponseSizesAsync(http, compactQuery);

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
            var errors = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : response.ReasonPhrase;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
            return;
        }

        var json = JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine(json);
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong ket noi duoc toi may chu ({ex.Message}).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi phia may khach: {ex.Message}");
    }
}

static async Task CompareResponseSizesAsync(HttpClient http, string compactQuery)
{
    const string heading = "So sanh kich thuoc phan hoi cho man hinh danh sach";
    Console.WriteLine();
    Console.WriteLine(heading);
    Console.WriteLine(new string('-', heading.Length));

    try
    {
        var restResponse = await http.GetAsync("/api/assignments");
        var restBytes = (await restResponse.Content.ReadAsByteArrayAsync()).Length;

        var graphqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var graphqlBytes = (await graphqlResponse.Content.ReadAsByteArrayAsync()).Length;

        var reduction = restBytes > 0
            ? (1.0 - (double)graphqlBytes / restBytes) * 100.0
            : 0.0;

        Console.WriteLine($"REST    GET /api/assignments : {restBytes} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql        : {graphqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                    : {reduction:F1}%");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong do duoc kich thuoc phan hoi ({ex.Message}).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi khi do kich thuoc phan hoi: {ex.Message}");
    }
}

record GraphqlRequest(string Query);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
