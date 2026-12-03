using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

List<Book> books =
[
    new(1, "Clean Code", "Robert C. Martin", 2008, "Software Engineering"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Distributed Systems"),
    new(3, "The Pragmatic Programmer", "Andrew Hunt & David Thomas", 1999, "Software Craftsmanship"),
    new(4, "Domain-Driven Design", "Eric Evans", 2003, "Software Architecture"),
    new(5, "Building Microservices", "Sam Newman", 2021, "Distributed Systems")
];

string[] allowedBookFields = ["id", "title", "author", "year", "genre"];
var allowedBookFieldSet = new HashSet<string>(allowedBookFields, StringComparer.Ordinal);
var booksQueryRegex = new Regex(
    @"^\s*(?:query\s*)?\{\s*books\s*\{([^{}]*)\}\s*\}\s*$",
    RegexOptions.Compiled | RegexOptions.Singleline);

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var result = ExecuteQuery(request.Query);
    return result.HasErrors
        ? Results.BadRequest(result)
        : Results.Ok(result);
});

app.Run();

List<string>? ParseBookFields(string query)
{
    var match = booksQueryRegex.Match(query);
    if (!match.Success)
    {
        return null;
    }

    return match.Groups[1].Value
        .Split([' ', '\t', '\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToList();
}

GraphqlResponse ExecuteQuery(string? query)
{
    // Nac 1: Kiem tra truy van rong
    if (string.IsNullOrWhiteSpace(query))
    {
        return GraphqlResponse.Fail("Truy van GraphQL khong duoc de trong.");
    }

    // Nac 2: Kiem tra cu phap { books { ... } } va danh sach truong
    var fields = ParseBookFields(query);
    if (fields is null || fields.Count == 0)
    {
        return GraphqlResponse.Fail(
            "Cu phap truy van khong hop le. Hay dung dang: { books { id title } } (khong ho tro truy van long).");
    }

    // Nac 3: Kiem tra truong khong duoc ho tro (phan biet hoa thuong)
    var unsupportedFields = fields
        .Where(f => !allowedBookFieldSet.Contains(f))
        .Distinct(StringComparer.Ordinal)
        .ToList();

    if (unsupportedFields.Count > 0)
    {
        return GraphqlResponse.Fail(
            $"Truong khong duoc ho tro: {string.Join(", ", unsupportedFields)}. " +
            $"Cac truong hop le: {string.Join(", ", allowedBookFields)}.");
    }

    // Nac 4: Loc truong theo yeu cau va tra ket qua hop le
    var uniqueFields = fields.Distinct(StringComparer.Ordinal).ToList();
    var shapedBooks = books
        .Select(book => ShapeBook(book, uniqueFields))
        .ToList();

    return GraphqlResponse.Success(new { books = shapedBooks });
}

static Dictionary<string, object?> ShapeBook(Book book, IReadOnlyList<string> fields)
{
    var shaped = new Dictionary<string, object?>(fields.Count, StringComparer.Ordinal);
    foreach (var field in fields)
    {
        shaped[field] = field switch
        {
            "id" => book.Id,
            "title" => book.Title,
            "author" => book.Author,
            "year" => book.Year,
            "genre" => book.Genre,
            _ => throw new ArgumentException($"Unsupported field: {field}", nameof(fields))
        };
    }

    return shaped;
}

record Book(int Id, string Title, string Author, int Year, string Genre);

record GraphqlRequest(string? Query);

record GraphqlError(string Message);

record GraphqlResponse(
    object? Data,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    List<GraphqlError>? Errors = null)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Count: > 0 };

    public static GraphqlResponse Success(object data) => new(data, null);

    public static GraphqlResponse Fail(string message) => new(null, [new GraphqlError(message)]);
}
