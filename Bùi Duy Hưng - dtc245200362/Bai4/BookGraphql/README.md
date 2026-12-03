# BookGraphql (Phần 2)

## Cách chạy
- Máy chủ: `dotnet run --project src/BookGraphql.Api --urls http://localhost:5200`
- Máy khách: `dotnet run --project src/BookGraphql.Client -- http://localhost:5200`

## Bảng phá thử
| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| `{ books { Title } }` | 400 | 400 `"Truong khong ho tro: Title..."` | Phân biệt hoa thường (`Ordinal`) |
| `{ book(id: 3) { title } }` | 400 | 400 `"Truy van can co dang: ..."` | Chưa hỗ trợ argument |
| `{ "query": "" }` | 400 | 400 `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `ExecuteQuery` |
| `GET /graphql` | 405 | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost` |
| Bỏ `Content-Type` | 415 | `415 Unsupported Media Type` | Cần `application/json` |
