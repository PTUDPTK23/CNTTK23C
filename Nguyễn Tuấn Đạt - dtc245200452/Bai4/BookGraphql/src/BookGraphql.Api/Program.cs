using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"))
    && !args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase)))
{
    builder.WebHost.UseUrls("http://localhost:5200");
}

var app = builder.Build();

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Architecture", "Robert C. Martin", 2017, "Architecture"),
    new(4, "The Pragmatic Programmer", "David Thomas & Andrew Hunt", 2019, "Software Engineering"),
    new(5, "Building Microservices", "Sam Newman", 2021, "Distributed Systems")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = ExecuteQuery(request.Query, books);
    return response.HasErrors ? Results.BadRequest(response) : Results.Ok(response);
});

app.Run();

static List<string> ParseBookFields(string query)
{
    var match = Regex.Match(
        query,
        @"books\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
        RegexOptions.IgnoreCase);

    if (!match.Success)
    {
        return [];
    }

    return match.Groups["fields"].Value
        .Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.Ordinal)
        .ToList();
}

static GraphqlResponse ExecuteQuery(string? query, List<Book> books)
{
    if (string.IsNullOrWhiteSpace(query))
    {
        return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
    }

    var requestedFields = ParseBookFields(query);
    if (requestedFields.Count == 0)
    {
        return GraphqlResponse.FromError("Truy van can co dang: query { books { id title } }.");
    }

    HashSet<string> supportedFields = new(["id", "title", "author", "year", "genre"], StringComparer.Ordinal);
    var unsupported = requestedFields.Where(f => !supportedFields.Contains(f)).ToList();
    if (unsupported.Count > 0)
    {
        return GraphqlResponse.FromError(
            $"Truong khong ho tro: {string.Join(", ", unsupported)}. Cac truong ho tro: id, title, author, year, genre");
    }

    var shaped = books.Select(book => ShapeBook(book, requestedFields)).ToList();
    return GraphqlResponse.FromData(new Dictionary<string, object?>
    {
        ["books"] = shaped
    });
}

static Dictionary<string, object?> ShapeBook(Book book, List<string> fields)
{
    var item = new Dictionary<string, object?>(StringComparer.Ordinal);
    foreach (var field in fields)
    {
        item[field] = field switch
        {
            "id" => book.Id,
            "title" => book.Title,
            "author" => book.Author,
            "year" => book.Year,
            "genre" => book.Genre,
            _ => null
        };
    }

    return item;
}

record Book(int Id, string Title, string Author, int Year, string Genre);

record GraphqlRequest(string? Query);

sealed record GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);

    public static GraphqlResponse FromError(string message) => new(null, [message]);
}
