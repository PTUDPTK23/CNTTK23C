using Submission.GraphqlApi.DTOs;
using Submission.GraphqlApi.Models;

namespace Submission.GraphqlApi;

/// <summary>
/// Bộ thực thi truy vấn GraphQL tối giản cho EduSubmit.
/// </summary>
public sealed class SimpleGraphqlExecutor
{
    private readonly List<Assignment> _assignments;

    public SimpleGraphqlExecutor(List<Assignment> assignments)
    {
        _assignments = assignments;
    }

    public GraphqlResponse Execute(string? query)
    {
        return GraphqlResponse.FromError("Chua cai dat phan tich truy van.");
    }
}
