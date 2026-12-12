namespace GraphqlSubmissionSystem.Tests;

public class SimpleGraphqlExecutorTests
{
    private static List<Assignment> SampleAssignments() =>
    [
        new(
            Id: 1,
            Title: "Bai tap REST API",
            Description: "Xay dung API quan ly bai tap va luot nop.",
            DueDate: new DateOnly(2026, 3, 15),
            IsOpen: true,
            Submissions:
            [
                new Submission("SV001", "received"),
                new Submission("SV002", "graded")
            ]),
        new(
            Id: 2,
            Title: "Bai tap GraphQL",
            Description: "Dung diem cuoi /graphql.",
            DueDate: new DateOnly(2026, 3, 29),
            IsOpen: false,
            Submissions: [])
    ];

    [Fact]
    public void Execute_CompactStudentQuery_ReturnsIdTitleIsOpenOnly()
    {
        var executor = new SimpleGraphqlExecutor(SampleAssignments());
        var response = executor.Execute("query { assignments { id title isOpen } }");

        Assert.False(response.HasErrors);
        var items = Assert.IsType<Dictionary<string, object?>[]>(response.Data!["assignments"]);
        Assert.Equal(2, items.Length);
        Assert.Equal(new[] { "id", "title", "isOpen" }, items[0].Keys.ToArray());
        Assert.Equal(true, items[0]["isOpen"]);
    }

    [Fact]
    public void Execute_DashboardQuery_ComputesSubmissionCountAndFormatsDueDate()
    {
        var executor = new SimpleGraphqlExecutor(SampleAssignments());
        var response = executor.Execute("query { assignments { id title dueDate submissionCount } }");

        Assert.False(response.HasErrors);
        var items = Assert.IsType<Dictionary<string, object?>[]>(response.Data!["assignments"]);
        Assert.Equal("2026-03-15", items[0]["dueDate"]);
        Assert.Equal(2, items[0]["submissionCount"]);
        Assert.Equal(0, items[1]["submissionCount"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Execute_EmptyQuery_ReturnsError(string? query)
    {
        var executor = new SimpleGraphqlExecutor(SampleAssignments());
        var response = executor.Execute(query);

        Assert.True(response.HasErrors);
        Assert.Contains("khong duoc rong", response.Errors![0]);
    }

    [Fact]
    public void Execute_UnsupportedField_ReturnsError()
    {
        var executor = new SimpleGraphqlExecutor(SampleAssignments());
        var response = executor.Execute("query { assignments { id score } }");

        Assert.True(response.HasErrors);
        Assert.Contains("Truong khong ho tro: score", response.Errors![0]);
    }

    [Fact]
    public void Execute_WrongCaseField_IsCaseSensitive()
    {
        var executor = new SimpleGraphqlExecutor(SampleAssignments());
        var response = executor.Execute("query { assignments { Title } }");

        Assert.True(response.HasErrors);
        Assert.Contains("Truong khong ho tro: Title", response.Errors![0]);
    }

    [Fact]
    public void Execute_NestedSelection_ReturnsFormatError()
    {
        var executor = new SimpleGraphqlExecutor(SampleAssignments());
        var response = executor.Execute("{ assignments { title submissions { status } } }");

        Assert.True(response.HasErrors);
        Assert.Contains("Truy van can co dang", response.Errors![0]);
    }
}
