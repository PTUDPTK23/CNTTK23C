using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5200");

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Technology"),
    new(3, "The Pragmatic Programmer", "David Thomas and Andrew Hunt", 2019, "Programming"),
    new(4, "Clean Code", "Robert C. Martin", 2008, "Programming"),
    new(5, "Refactoring", "Martin Fowler", 2018, "Software Engineering")
};

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new { service = "BookGraphqlApi", graphqlEndpoint = "/graphql" }));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = ExecuteQuery(request.Query, books);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

static string[] ParseBookFields(string query)
{
    var normalizedQuery = Regex.Replace(query, @"\s+", " ");
    var match = Regex.Match(
        normalizedQuery,
        @"books\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
        RegexOptions.IgnoreCase);

    return match.Success
        ? match.Groups["fields"].Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray()
        : [];
}

static GraphqlResponse ExecuteQuery(string? query, IReadOnlyList<Book> books)
{
    if (string.IsNullOrWhiteSpace(query))
    {
        return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
    }

    var requestedFields = ParseBookFields(query);
    if (requestedFields.Length == 0)
    {
        return GraphqlResponse.FromError("Truy van can co dang: query { books { id title } }.");
    }

    var supportedFields = new HashSet<string>(
        ["id", "title", "author", "year", "genre"],
        StringComparer.Ordinal);
    var unsupportedField = requestedFields.FirstOrDefault(field => !supportedFields.Contains(field));
    if (unsupportedField is not null)
    {
        return GraphqlResponse.FromError(
            $"Truong khong ho tro: {unsupportedField}. Cac truong ho tro: id, title, author, year, genre");
    }

    var shapedBooks = books.Select(book => ShapeBook(book, requestedFields)).ToArray();
    return GraphqlResponse.FromData(new Dictionary<string, object?> { ["books"] = shapedBooks });
}

static Dictionary<string, object?> ShapeBook(Book book, IEnumerable<string> requestedFields)
{
    var values = new Dictionary<string, object?>
    {
        ["id"] = book.Id,
        ["title"] = book.Title,
        ["author"] = book.Author,
        ["year"] = book.Year,
        ["genre"] = book.Genre
    };

    return requestedFields.ToDictionary(field => field, field => values[field], StringComparer.Ordinal);
}

record Book(int Id, string Title, string Author, int Year, string Genre);
record GraphqlRequest(string? Query);

sealed record GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };

    public static GraphqlResponse FromData(Dictionary<string, object?> data) => new(data, null);

    public static GraphqlResponse FromError(string error) => new(null, [error]);
}
