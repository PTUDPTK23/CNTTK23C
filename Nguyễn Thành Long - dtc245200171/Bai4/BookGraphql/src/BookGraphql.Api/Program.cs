using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "The Pragmatic Programmer", "David Thomas and Andrew Hunt", 2019, "Programming"),
    new(4, "Clean Architecture", "Robert C. Martin", 2017, "Architecture"),
    new(5, "Refactoring", "Martin Fowler", 2018, "Programming")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest? request) =>
{
    var response = ExecuteQuery(request?.Query, books);
    return response.Errors is { Length: > 0 }
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

static GraphqlResponse ExecuteQuery(string? query, IReadOnlyList<Book> books)
{
    if (string.IsNullOrWhiteSpace(query))
    {
        return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");
    }

    var match = Regex.Match(
        query,
        @"\bbooks\s*\{([^}]*)\}",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));
    if (!match.Success)
    {
        return GraphqlResponse.FromError("Truy van can co dang: query { books { id title } }.");
    }

    var requestedFields = Regex.Matches(
            match.Groups[1].Value,
            @"\b[A-Za-z_][A-Za-z0-9_]*\b",
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1))
        .Select(field => field.Value)
        .Distinct(StringComparer.Ordinal)
        .ToArray();

    if (requestedFields.Length == 0)
    {
        return GraphqlResponse.FromError("Truy van can yeu cau it nhat mot truong cua books.");
    }

    var supportedFields = new[] { "id", "title", "author", "year", "genre" };
    var unsupportedFields = requestedFields
        .Except(supportedFields, StringComparer.Ordinal)
        .ToArray();
    if (unsupportedFields.Length > 0)
    {
        return GraphqlResponse.FromError(
            $"Truong khong ho tro: {string.Join(", ", unsupportedFields)}. Cac truong ho tro: {string.Join(", ", supportedFields)}.");
    }

    var result = books
        .Select(book => ShapeBook(book, requestedFields))
        .ToArray();
    return new GraphqlResponse(new { books = result }, null);
}

static Dictionary<string, object?> ShapeBook(Book book, IReadOnlyList<string> requestedFields)
{
    var shaped = new Dictionary<string, object?>(StringComparer.Ordinal);
    foreach (var field in requestedFields)
    {
        shaped[field] = field switch
        {
            "id" => book.Id,
            "title" => book.Title,
            "author" => book.Author,
            "year" => book.Year,
            "genre" => book.Genre,
            _ => null
        };
    }

    return shaped;
}

sealed record Book(int Id, string Title, string Author, int Year, string Genre);
sealed record GraphqlRequest(string? Query);
sealed record GraphqlResponse(object? Data, string[]? Errors)
{
    public static GraphqlResponse FromError(string message) => new(null, [message]);
}
