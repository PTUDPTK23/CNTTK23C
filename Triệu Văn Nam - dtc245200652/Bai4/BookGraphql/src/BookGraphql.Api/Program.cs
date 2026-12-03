var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Architecture", "Robert C. Martin", 2017, "Architecture"),
    new(4, "The Pragmatic Programmer", "Andrew Hunt, David Thomas", 2019, "Programming"),
    new(5, "Building Microservices", "Sam Newman", 2021, "Distributed Systems")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql",
    bookCount = books.Count
}));

app.MapPost("/graphql", (GraphqlRequest request) => Results.Ok(request));

app.Run();

record Book(int Id, string Title, string Author, int Year, string Genre);

record GraphqlRequest(string? Query);
