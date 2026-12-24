# BookGraphql (Phần 2 – Luyện tập GraphQL tối giản)

- **Sinh viên:** Lê Sơn Bá (`DTC245140150`)
- **Cổng máy chủ:** `http://localhost:5200`

## Chạy thử

```powershell
# Terminal 1
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200

# Terminal 2
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

## Kết quả chạy thật (`BookGraphql.Client`)

- `GET http://localhost:5200/` → `200 {"service":"BookGraphqlApi","graphqlEndpoint":"/graphql"}`
- `compactQuery` (`id`, `title`) → `200`, mỗi cuốn chỉ trả về 2 khóa `id`, `title`.
- `fullQuery` (`id`, `title`, `author`, `year`, `genre`) → `200`, đủ 5 khóa cho cả 5 cuốn sách.
- `invalidQuery` (`id`, `price`) → `400`: `Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre.`

## Bảng phá thử (5 ca thực nghiệm)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ books { Title } }` | 400 báo trường không hỗ trợ | `400` `"Truong khong ho tro: Title..."` | Tên trường trong `supportedFields` so khớp bằng `StringComparer.Ordinal` (phân biệt hoa thường). |
| `{ book(id: 3) { title } }` | 400 báo sai dạng truy vấn | `400` `"Truy van can co dang: query { books { id title } }."` | Bản tối giản chỉ khớp Regex `books { ... }`, chưa hỗ trợ `book` đơn lẻ và argument. |
| `POST /graphql` với `{"query": ""}` | 400 báo truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `ExecuteQuery` kiểm tra `string.IsNullOrWhiteSpace(query)`. |
| `GET /graphql` | 405 Method Not Allowed | `405` (thân rỗng) | Chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| `POST /graphql` thiếu header `Content-Type` | 415 Unsupported Media Type | `415` (thân rỗng) | ASP.NET Core model binding yêu cầu `Content-Type: application/json`. |
