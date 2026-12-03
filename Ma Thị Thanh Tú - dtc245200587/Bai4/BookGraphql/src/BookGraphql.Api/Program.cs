using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Bước 2: dữ liệu mẫu trong bộ nhớ (thay cho CSDL)
var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Code", "Robert C. Martin", 2008, "Programming"),
    new(4, "Eloquent JavaScript", "Marijn Haverbeke", 2018, "Web"),
    new(5, "Pro ASP.NET Core", "Adam Freeman", 2023, "Web")
};

// Bước 3: một điểm cuối duy nhất
app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = ExecuteQuery(request.Query, books);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

// Bước 4: đọc danh sách trường trong "books { ... }"
static List<string> ParseBookFields(string query)
{
    var normalized = Regex.Replace(query, @"\s+", " ");
    var match = Regex.Match(normalized,
        @"books\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}",
        RegexOptions.IgnoreCase);
    if (!match.Success)
        return [];
    return match.Groups["fields"].Value
        .Split(' ', StringSplitOptions.RemoveEmptyEntries
                  | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.Ordinal)
        .ToList();
}

// Bước 5: kiểm tra theo 4 nấc
static GraphqlResponse ExecuteQuery(string? query, List<Book> books)
{
    string[] supported = ["id", "title", "author", "year", "genre"];

    if (string.IsNullOrWhiteSpace(query))                         // nấc 1
        return GraphqlResponse.FromError("Truy van GraphQL khong duoc rong.");

    var requestedFields = ParseBookFields(query);                 // nấc 2
    if (requestedFields.Count == 0)
        return GraphqlResponse.FromError(
            "Truy van can co dang: query { books { id title } }.");

    var supportedFields = new HashSet<string>(supported, StringComparer.Ordinal); // "lược đồ" thu nhỏ
    var unsupported = requestedFields
        .Where(f => !supportedFields.Contains(f)).ToArray();
    if (unsupported.Length > 0)                                   // nấc 3
        return GraphqlResponse.FromError(
            $"Truong khong ho tro: {string.Join(", ", unsupported)}. " +
            $"Cac truong ho tro: {string.Join(", ", supported)}");

    var shaped = books.Select(b => ShapeBook(b, requestedFields)).ToArray();
    return GraphqlResponse.FromData(new() { ["books"] = shaped });  // nấc 4
}

// Bước 6: bộ phân giải mức đối tượng
static Dictionary<string, object?> ShapeBook(Book book, List<string> fields)
{
    var shaped = new Dictionary<string, object?>();
    foreach (var field in fields)
    {
        shaped[field] = field switch
        {
            "id"     => book.Id,
            "title"  => book.Title,
            "author" => book.Author,
            "year"   => book.Year,
            "genre"  => book.Genre,
            _        => null
        };
    }
    return shaped;
}

// Bước 7: phản hồi luôn có data (thành công) hoặc errors (thất bại)
sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    string[]? Errors)
{
    [JsonIgnore]
    public bool HasErrors => Errors is { Length: > 0 };
    public static GraphqlResponse FromData(Dictionary<string, object?> data)
        => new(data, null);
    public static GraphqlResponse FromError(string message)
        => new(null, [message]);
}

// Bước 2: record C# cài đặt lược đồ SDL (type Book)
record Book(int Id, string Title, string Author, int Year, string Genre);

record GraphqlRequest(string? Query);
