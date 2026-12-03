using System.Text.RegularExpressions;
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Dữ liệu mẫu trong bộ nhớ (thay cho CSDL)
var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Code", "Robert C. Martin", 2008, "Programming"),
    new(4, "ASP.NET Core in Action", "Andrew Lock", 2021, "Web"),
    new(5, "The Pragmatic Programmer", "Andrew Hunt", 1999, "Programming")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

// Tạm trả lại nguyên yêu cầu để thử; bước 5 mới gọi ExecuteQuery
app.MapPost("/graphql", (GraphqlRequest request) => Results.Ok(ParseBookFields(request.Query)));

app.Run();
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
// Lược đồ SDL:  type Book { id: ID!  title: String!  author: String!  year: Int  genre: String }
record Book(int Id, string Title, string Author, int Year, string Genre);
record GraphqlRequest(string Query);