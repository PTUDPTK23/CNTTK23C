# GraphqlSubmissionSystem (EduSubmit GraphQL)

He thong truy van bai tap va luot nop bang GraphQL don gian tren .NET (cong http://localhost:5000).

## Cau truc du an
- src/Submission.GraphqlApi: Web API cung cap diem cuoi POST /graphql va SimpleGraphqlExecutor.
- src/Submission.GraphqlClient: Console client goi /graphql cho giao dien sinh vien, giang vien va kiem tra truy van loi.

## Cach chay
1. Khoi dong API:
   dotnet run --project src/Submission.GraphqlApi/Submission.GraphqlApi.csproj --urls http://localhost:5000
2. Chay Client:
   dotnet run --project src/Submission.GraphqlClient/Submission.GraphqlClient.csproj -- http://localhost:5000
