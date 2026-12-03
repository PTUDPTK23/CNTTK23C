var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// 4.2.1: Du lieu mau – kho sach trong bo nho
var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "The Pragmatic Programmer", "David Thomas", 2019, "Engineering"),
    new(4, "Clean Code", "Robert C. Martin", 2008, "Engineering"),
    new(5, "Learning GraphQL", "Eve Porcello", 2018, "Web")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql",
    totalBooks = books.Count
}));

// Tam thoi nhan truy van va phan hoi lai o buoc B3 truoc khi cai bo phan giai
app.MapPost("/graphql", (GraphqlRequest request) => Results.Ok(new
{
    receivedQuery = request.Query
}));

app.Run();

// 4.2.1: Kieu du lieu mien – tuong ung voi type Book trong luoc do GraphQL
record Book(int Id, string Title, string Author, int Year, string Genre);

// 4.2.4: Kieu du lieu nhan truy van tu may khach
record GraphqlRequest(string? Query);
