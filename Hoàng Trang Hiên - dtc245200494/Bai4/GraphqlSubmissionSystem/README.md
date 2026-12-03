# GraphqlSubmissionSystem (EduSubmit GraphQL)

Xem báo cáo chi tiết (5 câu hỏi thiết kế, giải thích `Dictionary`/`JsonElement`, chọn REST hay GraphQL, kết quả đo byte, `requests.http` và bảng phá thử) tại [../README.md](../README.md).

## Chạy nhanh
Terminal 1 (máy chủ, cổng 5000):
```bash
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2 (máy khách):
```bash
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```
