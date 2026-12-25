
using System.Net.Http.Json;

var serverUrl = args.FirstOrDefault() ?? "http://localhost:5177";

using var http = new HttpClient
{
    BaseAddress = new Uri(serverUrl.TrimEnd('/') + "/")
};

var compactQuery = """
query {
    books {
        id
        title
    }
}
""";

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

var invalidQuery = """
query {
    books {
        id
        title
        price
    }
}
""";

try
{
    await SendQueryAsync(http, "TRUY VAN RUT GON", compactQuery);
    await SendQueryAsync(http, "TRUY VAN DAY DU", fullQuery);
    await SendQueryAsync(http, "TRUY VAN LOI", invalidQuery);
}
catch (Exception ex)
{
    Console.WriteLine();
    Console.WriteLine("===== CO LOI XAY RA =====");
    Console.WriteLine(ex.ToString());
}

static async Task SendQueryAsync(
    HttpClient http,
    string title,
    string query)
{
    Console.WriteLine();
    Console.WriteLine("===== " + title + " =====");

    var response = await http.PostAsJsonAsync(
        "graphql",
        new GraphqlRequest(query));

    var body = await response.Content.ReadAsStringAsync();

    Console.WriteLine("HTTP Status: " + (int)response.StatusCode);
    Console.WriteLine("Noi dung phan hoi:");
    Console.WriteLine(body);
}

record GraphqlRequest(string Query);

