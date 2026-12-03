using System.Net.Http.Json;

var baseUrl = args.FirstOrDefault() ?? "http://localhost:5088";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

Console.WriteLine("REST /api/assignments:");
Console.WriteLine(await http.GetStringAsync("/api/assignments"));

var graphQl = new
{
    query = "query($id: Int!) { first: book(id: $id) { id title description } }",
    variables = new { id = 2 }
};
var response = await http.PostAsJsonAsync("/graphql", graphQl);
Console.WriteLine("GraphQL /graphql:");
Console.WriteLine(await response.Content.ReadAsStringAsync());

var mutation = new
{
    query = "mutation { submitAssignment(assignmentId: 2, studentCode: \"SV001\", repositoryUrl: \"https://github.com/demo/repo\") { id status } }"
};
var mutationResponse = await http.PostAsJsonAsync("/graphql", mutation);
Console.WriteLine("GraphQL mutation:");
Console.WriteLine(await mutationResponse.Content.ReadAsStringAsync());
