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

app.MapGet("/", () => Results.Ok(new
{
    service = "BookGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.Run();

record Book(int Id, string Title, string Author, int Year, string Genre);
