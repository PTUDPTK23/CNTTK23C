namespace BookGraphql.Tests;

public class BookGraphqlTests
{
    private static List<Book> SampleBooks() =>
    [
        new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
        new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture")
    ];

    [Fact]
    public void ExecuteQuery_CompactFields_ReturnsOnlyRequestedKeys()
    {
        var response = BookGraphqlExecutor.ExecuteQuery("query { books { id title } }", SampleBooks());

        Assert.False(response.HasErrors);
        Assert.NotNull(response.Data);
        var books = Assert.IsType<Dictionary<string, object?>[]>(response.Data["books"]);
        Assert.Equal(2, books.Length);
        Assert.Equal(new[] { "id", "title" }, books[0].Keys.ToArray());
        Assert.Equal("C# in Depth", books[0]["title"]);
    }

    [Fact]
    public void ExecuteQuery_DuplicateFields_DeduplicatesKeys()
    {
        var response = BookGraphqlExecutor.ExecuteQuery("{ books { id id title } }", SampleBooks());

        Assert.False(response.HasErrors);
        var books = Assert.IsType<Dictionary<string, object?>[]>(response.Data!["books"]);
        Assert.Equal(new[] { "id", "title" }, books[0].Keys.ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ExecuteQuery_EmptyOrNull_ReturnsError(string? query)
    {
        var response = BookGraphqlExecutor.ExecuteQuery(query, SampleBooks());

        Assert.True(response.HasErrors);
        Assert.Null(response.Data);
        Assert.Contains("khong duoc rong", response.Errors![0]);
    }

    [Fact]
    public void ExecuteQuery_UnsupportedField_ReturnsError()
    {
        var response = BookGraphqlExecutor.ExecuteQuery("query { books { id price } }", SampleBooks());

        Assert.True(response.HasErrors);
        Assert.Contains("Truong khong ho tro: price", response.Errors![0]);
    }

    [Fact]
    public void ExecuteQuery_WrongCaseField_IsCaseSensitive()
    {
        var response = BookGraphqlExecutor.ExecuteQuery("query { books { Title } }", SampleBooks());

        Assert.True(response.HasErrors);
        Assert.Contains("Truong khong ho tro: Title", response.Errors![0]);
    }

    [Fact]
    public void ExecuteQuery_InvalidSyntaxWithoutBooksBlock_ReturnsFormatError()
    {
        var response = BookGraphqlExecutor.ExecuteQuery("query { book(id: 1) { title } }", SampleBooks());

        Assert.True(response.HasErrors);
        Assert.Contains("Truy van can co dang", response.Errors![0]);
    }
}
