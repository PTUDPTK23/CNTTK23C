using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

// Man hinh 1: Danh sach gon cho sinh vien (3 truong)
var compactQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

// Man hinh 2: Bang dieu khien giang vien (4 truong, co truong tinh ra submissionCount)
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

// Bai tap 1: Truy van co truong maxPoints moi them
var maxPointsQuery = """
query {
  assignments {
    id
    title
    maxPoints
  }
}
""";

// Truy van loi: thu nghiem xu ly loi phia may khach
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
    await SendGraphqlQueryAsync(http, "Truy van gon cho danh sach bai tap (sinh vien)", compactQuery);
    await SendGraphqlQueryAsync(http, "Truy van cho bang dieu khien giang vien", dashboardQuery);
    await SendGraphqlQueryAsync(http, "BT1 - Truy van them truong maxPoints", maxPointsQuery);
    await SendGraphqlQueryAsync(http, "Truy van loi - truong khong ho tro", invalidQuery);

    // Buoc 7: Do kich thuoc phan hoi that giua REST va GraphQL
    await ComparePayloadBytesAsync(http, compactQuery);
}
catch (HttpRequestException ex)
{
    Console.WriteLine($"Khong ket noi duoc toi may chu {baseUrl}: {ex.Message}");
}

static async Task SendGraphqlQueryAsync(HttpClient http, string title, string query)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
    var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

    if (!response.IsSuccessStatusCode)
    {
        var errorMessage = body?.Errors is { Length: > 0 }
            ? string.Join("; ", body.Errors)
            : response.ReasonPhrase;
        Console.WriteLine($"Loi {(int)response.StatusCode}: {errorMessage}");
        Console.WriteLine();
        return;
    }

    var json = JsonSerializer.Serialize(body?.Data, new JsonSerializerOptions
    {
        WriteIndented = true
    });
    Console.WriteLine(json);
    Console.WriteLine();
}

static async Task ComparePayloadBytesAsync(HttpClient http, string compactQuery)
{
    var restResponse = await http.GetAsync("/api/assignments");
    var restBody = await restResponse.Content.ReadAsStringAsync();
    var restBytes = Encoding.UTF8.GetByteCount(restBody);

    var graphqlResponse = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
    var graphqlBody = await graphqlResponse.Content.ReadAsStringAsync();
    var graphqlBytes = Encoding.UTF8.GetByteCount(graphqlBody);

    var reduction = restBytes > 0
        ? (1.0 - (double)graphqlBytes / restBytes) * 100
        : 0;

    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");
    Console.WriteLine($"REST    GET  /api/assignments : {restBytes} byte (du moi truong)");
    Console.WriteLine($"GraphQL POST /graphql         : {graphqlBytes} byte (id, title, isOpen)");
    Console.WriteLine($"GraphQL nhe hon REST          : {reduction:F1}%");
}

record GraphqlRequest(string Query);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
