using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
    ? args[0]
    : "http://localhost:5000";

using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

// 1. BT1 + BT2: truy van long assignments { ... submissions { ... } }
var nestedQuery = """
query {
  assignments(isOpen: true) {
    id
    title
    maxPoints
    submissions {
      studentCode
      status
    }
  }
}
""";

// 2. Variable + argument: chi tiet mot bai tap
var detailWithVariableQuery = """
query ChiTiet($id: ID!) {
  assignment(id: $id) {
    title
    submissionCount
    submissions {
      studentCode
      status
    }
  }
}
""";

// 3. Alias: 2 danh sach trong 1 luot di-ve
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

// 4. Mutation: nop bai tap 2 (mo) va thu nop vao bai tap 3 (da dong)
var submitMutation = """
mutation Nop($a: ID!, $c: String!) {
  submitAssignment(assignmentId: $a, studentCode: $c) {
    studentCode
    status
  }
}
""";

var countAfterMutationQuery = """
query {
  assignment(id: 2) {
    id
    title
    submissionCount
  }
}
""";

// 5. Kiem tra loi (truong la trong kieu con + khong tim thay -> null)
var nestedErrorQuery = """
query {
  assignments {
    title
    submissions {
      score
    }
  }
}
""";

var notFoundQuery = """
query {
  assignment(id: 99) {
    title
  }
}
""";

await SendAsync(http, "BT1 + BT2 - Truy van long (dang mo + submissions)", nestedQuery);
await SendAsync(http, "Variable - Chi tiet bai tap id = 2", detailWithVariableQuery, new { id = 2 }, "ChiTiet");
await SendAsync(http, "Alias - dangMo va daDong trong mot truy van", aliasQuery);
await SendAsync(http, "Mutation - Nop bai tap 2 cho SV003", submitMutation, new { a = 2, c = "SV003" }, "Nop");
await SendAsync(http, "Doc lai submissionCount cua bai tap 2 sau mutation", countAfterMutationQuery);
await SendAsync(http, "Mutation loi - Nop vao bai tap 3 da dong", submitMutation, new { a = 3, c = "SV003" }, "Nop");
await SendAsync(http, "Loi kiem tra luoc do kieu con (submissions.score)", nestedErrorQuery);
await SendAsync(http, "Khong tim thay assignment(id: 99) -> data.assignment = null", notFoundQuery);

// 6. BT3 - Do hieu nang 10 lan goi REST vs GraphQL (id, title)
await BenchmarkRestVsGraphqlAsync(http);

static async Task SendAsync(
    HttpClient http,
    string title,
    string query,
    object? variables = null,
    string? operationName = null)
{
    Console.WriteLine();
    Console.WriteLine(title);
    Console.WriteLine(new string('-', title.Length));

    try
    {
        var response = await http.PostAsJsonAsync(
            "/graphql",
            new GraphqlRequest(query, variables, operationName));
        var body = await response.Content.ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            var errors = body?.Errors is { Length: > 0 }
                ? string.Join("; ", body.Errors)
                : response.ReasonPhrase;
            Console.WriteLine($"Loi {(int)response.StatusCode}: {errors}");
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true }));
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

static async Task BenchmarkRestVsGraphqlAsync(HttpClient http)
{
    const string heading = "BT3 - Do hieu nang 10 lan goi (id, title)";
    Console.WriteLine();
    Console.WriteLine(heading);
    Console.WriteLine(new string('-', heading.Length));

    const int iterations = 10;
    const string query = "{ assignments { id title } }";

    try
    {
        // Lam nong 1 luot de loai bo chi phi JIT / khoi tao ket noi lan dau
        await http.GetAsync("/api/assignments");
        await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));

        long restTotalBytes = 0;
        var restWatch = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var res = await http.GetAsync("/api/assignments");
            res.EnsureSuccessStatusCode();
            var bytes = await res.Content.ReadAsByteArrayAsync();
            restTotalBytes += bytes.Length;
        }
        restWatch.Stop();

        long graphqlTotalBytes = 0;
        var graphqlWatch = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            var res = await http.PostAsJsonAsync("/graphql", new GraphqlRequest(query));
            res.EnsureSuccessStatusCode();
            var bytes = await res.Content.ReadAsByteArrayAsync();
            graphqlTotalBytes += bytes.Length;
        }
        graphqlWatch.Stop();

        var ratio = graphqlTotalBytes > 0
            ? (double)restTotalBytes / graphqlTotalBytes
            : 0.0;

        Console.WriteLine($"REST GET /api/assignments ({iterations} lan): {restTotalBytes} byte | {restWatch.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"GraphQL POST /graphql     ({iterations} lan): {graphqlTotalBytes} byte | {graphqlWatch.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"GraphQL nho hon REST      : {ratio:F2}x");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Khong chay duoc benchmark ({ex.Message}).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi khi do hieu nang: {ex.Message}");
    }
}

record GraphqlRequest(string Query, object? Variables = null, string? OperationName = null);

record GraphqlResponse(JsonElement? Data, string[]? Errors);
