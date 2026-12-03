using System.Text.Json;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "Clean Code", "Robert C. Martin", 2008, "Software"),
    new(2, "The Pragmatic Programmer", "Andrew Hunt", 1999, "Software"),
    new(3, "Design Patterns", "Erich Gamma", 1994, "Software"),
    new(4, "Refactoring", "Martin Fowler", 1999, "Software"),
    new(5, "Domain-Driven Design", "Eric Evans", 2003, "Software")
};

app.MapGet("/", () => new
{
    service = "BookGraphql.Api",
    graphqlEndpoint = "/graphql"
});

app.MapPost("/graphql", async (HttpRequest request) =>
{
    if (!request.HasJsonContentType())
    {
        return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
    }

    GraphqlRequest? graphqlRequest;
    try
    {
        graphqlRequest = await request.ReadFromJsonAsync<GraphqlRequest>();
    }
    catch (JsonException)
    {
        return GraphqlErrors.BadRequest("Request body must be valid JSON.");
    }

    if (graphqlRequest is null)
    {
        return GraphqlErrors.BadRequest("Request body is required.");
    }

    return BookQueryExecutor.ExecuteQuery(graphqlRequest.Query, books);
});

app.Run("http://localhost:5200");

public sealed record Book(int Id, string Title, string Author, int Year, string Genre);

public sealed record GraphqlRequest(string Query);

internal static class BookQueryExecutor
{
    private static readonly HashSet<string> SupportedFields =
        new(["id", "title", "author", "year", "genre"], StringComparer.Ordinal);

    private static readonly Regex BooksSelection =
        new(@"\bbooks\s*\{(?<fields>[^{}]*)\}", RegexOptions.Compiled);

    private static readonly Regex FieldName =
        new(@"\b[A-Za-z_][A-Za-z0-9_]*\b", RegexOptions.Compiled);

    public static IResult ExecuteQuery(string query, IReadOnlyList<Book> books)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return GraphqlErrors.BadRequest("Query must not be empty.");
        }

        var selection = BooksSelection.Match(query);
        if (!selection.Success)
        {
            return GraphqlErrors.BadRequest("Expected a books { ... } selection.");
        }

        var fields = ParseBookFields(selection.Groups["fields"].Value);
        if (fields.Count == 0)
        {
            return GraphqlErrors.BadRequest("Select at least one book field.");
        }

        var unsupportedFields = fields.Where(field => !SupportedFields.Contains(field)).Distinct();
        if (unsupportedFields.Any())
        {
            return GraphqlErrors.BadRequest(
                $"Unsupported book field(s): {string.Join(", ", unsupportedFields)}.");
        }

        var shapedBooks = books.Select(book => ShapeBook(book, fields)).ToArray();
        return Results.Ok(new { data = new { books = shapedBooks } });
    }

    private static List<string> ParseBookFields(string selection)
    {
        return FieldName.Matches(selection)
            .Select(match => match.Value)
            .ToList();
    }

    private static Dictionary<string, object?> ShapeBook(Book book, IEnumerable<string> fields)
    {
        var shapedBook = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in fields.Distinct(StringComparer.Ordinal))
        {
            shapedBook[field] = field switch
            {
                "id" => book.Id,
                "title" => book.Title,
                "author" => book.Author,
                "year" => book.Year,
                "genre" => book.Genre,
                _ => throw new InvalidOperationException($"Unexpected validated field '{field}'.")
            };
        }

        return shapedBook;
    }
}

internal static class GraphqlErrors
{
    public static IResult BadRequest(string message) =>
        Results.BadRequest(new { errors = new[] { new { message } } });
}
