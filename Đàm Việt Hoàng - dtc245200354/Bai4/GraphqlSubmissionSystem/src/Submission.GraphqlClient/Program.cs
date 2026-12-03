using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5000";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

// 1. Danh sach sinh vien (Step 6)
var compactQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

// 2. Bang dieu khien giang vien (Step 6)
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

// 3. Truy van loi (Step 6)
var invalidQuery = """
query {
  assignments {
    id
    score
  }
}
""";

// 4. BT1: Truong maxPoints
var maxPointsQuery = """
query {
  assignments {
    id
    title
    maxPoints
  }
}
""";

// 5. BT2: Truy van long bang parser de quy
var nestedQuery = """
query {
  assignments {
    id
    title
    submissions {
      studentCode
      status
    }
  }
}
""";

// 6. Phan 2: Argument viet truc tiep
var argQuery = """
query {
  assignment(id: 2) {
    title
    dueDate
  }
}
""";

// 7. Phan 2: Variable ($id: ID!)
var variableQuery = """
query ChiTiet($id: ID!) {
  assignment(id: $id) {
    title
    dueDate
    submissions {
      studentCode
      status
    }
  }
}
""";

// 8. Phan 2: Alias (dangMo, daDong)
var aliasQuery = """
query {
  dangMo: assignments(isOpen: true) {
    id
    title
  }
  daDong: assignments(isOpen: false) {
    id
    title
  }
}
""";

// 9. Phan 2: Mutation (submitAssignment)
var submitMutation = """
mutation Nop($a: ID!, $c: String!) {
  submitAssignment(assignmentId: $a, studentCode: $c) {
    studentCode
    status
  }
}
""";

// 10. Phan 2: Loi cu phap (thieu dau '}') & Loi kiem tra luoc do long
var syntaxErrorQuery = "{ assignments { id }";
var nestedSchemaErrorQuery = "{ assignments { title submissions { score } } }";

// 11. BT3: Truy van 2 truong (id, title) de do 10 lan
var bt3Query = """
query {
  assignments {
    id
    title
  }
}
""";

await SendGraphqlQueryAsync(http, "1. Truy van gon cho danh sach sinh vien (id, title, isOpen)", compactQuery);
await SendGraphqlQueryAsync(http, "2. Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http, "3. Truy van loi - truong khong ho tro (score)", invalidQuery);
await SendGraphqlQueryAsync(http, "4. [BT1] Truy van truong maxPoints", maxPointsQuery);
await SendGraphqlQueryAsync(http, "5. [BT2] Truy van long assignments -> submissions", nestedQuery);
await SendGraphqlQueryAsync(http, "6. [Phan 2] Argument truc tiep: assignment(id: 2)", argQuery);
await SendGraphqlQueryAsync(http, "7a. [Phan 2] Variable ($id = 2)", variableQuery, new { id = 2 });
await SendGraphqlQueryAsync(http, "7b. [Phan 2] Variable ($id = 99 - khong tim thay -> data.assignment = null)", variableQuery, new { id = 99 });
await SendGraphqlQueryAsync(http, "8. [Phan 2] Alias: dangMo va daDong", aliasQuery);
await SendGraphqlQueryAsync(http, "9a. [Phan 2] Mutation nop bai thanh cong (id = 2, SV003)", submitMutation, new { a = 2, c = "SV003" });
await SendGraphqlQueryAsync(http, "9b. Kiem tra lai submissionCount cua bai 2 sau mutation", """query { assignment(id: 2) { id title submissionCount } }""");
await SendGraphqlQueryAsync(http, "9c. [Phan 2] Mutation loi nghiep vu - bai 3 da dong", submitMutation, new { a = 3, c = "SV003" });
await SendGraphqlQueryAsync(http, "9d. [Phan 2] Mutation loi nghiep vu - bai 99 khong ton tai", submitMutation, new { a = 99, c = "SV003" });
await SendGraphqlQueryAsync(http, "10a. [Phan 2] Loi cu phap (thieu dau '}')", syntaxErrorQuery);
await SendGraphqlQueryAsync(http, "10b. [Phan 2] Loi kiem tra luoc do o kieu con (submissions.score)", nestedSchemaErrorQuery);

await ComparePayloadSizeAsync(http, compactQuery);
await BenchmarkTenCallsAsync(http, "BT3 - id, title", bt3Query);

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string title,
    string query,
    object? variables = null)
{
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var response = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query, variables));

        if (response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.UnsupportedMediaType)
        {
            Console.WriteLine($"Loi HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");
            Console.WriteLine();
            return;
        }

        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            var errText = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : response.ReasonPhrase;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errText}");
            Console.WriteLine();
            return;
        }

        if (body?.Errors is { Length: > 0 })
        {
            Console.WriteLine($"Loi GraphQL: {string.Join("; ", body.Errors)}");
        }

        if (body?.Data is { } data)
        {
            var json = JsonSerializer.Serialize(
                data,
                new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine(json);
        }
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang (HttpRequestException): {ex.Message}");
    }

    Console.WriteLine();
}

static async Task ComparePayloadSizeAsync(HttpClient http, string compactQuery)
{
    Console.WriteLine("So sanh kich thuoc phan hoi cho man hinh danh sach");
    Console.WriteLine("--------------------------------------------------");

    try
    {
        var restRaw = await http.GetStringAsync("/api/assignments");
        var restBytes = Encoding.UTF8.GetByteCount(restRaw);

        var gqlResp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(compactQuery));
        var gqlRaw = await gqlResp.Content.ReadAsStringAsync();
        var gqlBytes = Encoding.UTF8.GetByteCount(gqlRaw);

        var savedPercent = restBytes > 0 ? (1.0 - (double)gqlBytes / restBytes) * 100.0 : 0;

        Console.WriteLine($"REST    GET /api/assignments : {restBytes} byte (du moi truong)");
        Console.WriteLine($"GraphQL POST /graphql        : {gqlBytes} byte (id, title, isOpen)");
        Console.WriteLine($"Tiet kiem                    : {restBytes - gqlBytes} byte ({savedPercent:F1}%)");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang (HttpRequestException): {ex.Message}");
    }

    Console.WriteLine();
}

static async Task BenchmarkTenCallsAsync(HttpClient http, string label, string query)
{
    Console.WriteLine($"Do hieu nang 10 lan goi ({label})");
    Console.WriteLine("--------------------------------------------------");

    try
    {
        // Warm-up 1 call
        _ = await http.GetStringAsync("/api/assignments");
        _ = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));

        long restTotalBytes = 0;
        var swRest = Stopwatch.StartNew();
        for (int i = 0; i < 10; i++)
        {
            var raw = await http.GetStringAsync("/api/assignments");
            restTotalBytes += Encoding.UTF8.GetByteCount(raw);
        }
        swRest.Stop();

        long gqlTotalBytes = 0;
        var swGql = Stopwatch.StartNew();
        for (int i = 0; i < 10; i++)
        {
            var resp = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
            var raw = await resp.Content.ReadAsStringAsync();
            gqlTotalBytes += Encoding.UTF8.GetByteCount(raw);
        }
        swGql.Stop();

        Console.WriteLine($"REST    GET /api/assignments (10 lan) : {restTotalBytes} byte | {swRest.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"GraphQL POST /graphql        (10 lan) : {gqlTotalBytes} byte | {swGql.Elapsed.TotalMilliseconds:F2} ms");
        if (gqlTotalBytes > 0)
        {
            Console.WriteLine($"Ty le byte REST / GraphQL            : {(double)restTotalBytes / gqlTotalBytes:F2}x (giam {restTotalBytes - gqlTotalBytes} byte)");
        }
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang (HttpRequestException): {ex.Message}");
    }

    Console.WriteLine();
}

record GraphqlRequest(string Query, object? Variables = null);
record GraphqlResponse(JsonElement? Data, string[]? Errors);
