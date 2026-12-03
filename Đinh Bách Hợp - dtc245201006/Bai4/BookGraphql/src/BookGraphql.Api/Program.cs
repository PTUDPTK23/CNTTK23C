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

Console.WriteLine($"Da nap {books.Count} cuon sach");   // tạm, để thấy kết quả; bước 3 sẽ xóa

app.Run();

// Lược đồ SDL:  type Book { id: ID!  title: String!  author: String!  year: Int  genre: String }
record Book(int Id, string Title, string Author, int Year, string Genre);