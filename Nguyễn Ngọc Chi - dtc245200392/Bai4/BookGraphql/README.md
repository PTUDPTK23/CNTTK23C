# BookGraphql (Phần 2 - Bài 4)

Ví dụ tối giản tự cài đặt 5 bước của máy chủ GraphQL (nhận yêu cầu, phân tích trường bằng Regex, kiểm tra theo lược đồ thu nhỏ, phân giải `ShapeBook`, trả về `{ data, errors }`) và máy khách dùng `HttpClient` + `JsonElement`.

## Cấu trúc

- `src/BookGraphql.Api`: Máy chủ ASP.NET Core Minimal API (`GET /`, `POST /graphql`), cổng mặc định `5200`.
- `src/BookGraphql.Client`: Máy khách console gửi 3 truy vấn (`compactQuery`, `fullQuery`, `invalidQuery`) tới `POST /graphql`.
- `requests.http`: 9 ca kiểm thử bằng REST Client.

## Cách chạy

Terminal 1 (máy chủ):

```powershell
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
```

Terminal 2 (máy khách):

```powershell
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

## Kết quả chạy thực tế

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "Clean Architecture" },
    { "id": 4, "title": "Domain-Driven Design" },
    { "id": 5, "title": "Refactoring" }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth", "author": "Jon Skeet", "year": 2019, "genre": "Programming" },
    { "id": 2, "title": "Designing Data-Intensive Applications", "author": "Martin Kleppmann", "year": 2017, "genre": "Architecture" },
    { "id": 3, "title": "Clean Architecture", "author": "Robert C. Martin", "year": 2017, "genre": "Architecture" },
    { "id": 4, "title": "Domain-Driven Design", "author": "Eric Evans", "year": 2003, "genre": "Design" },
    { "id": 5, "title": "Refactoring", "author": "Martin Fowler", "year": 2018, "genre": "Programming" }
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

## Phá thử (dự đoán → chạy thật → giải thích)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Truy vấn `{ books { Title } }` | Lỗi 400 vì sai chữ hoa | `400` `"Truong khong ho tro: Title..."` | Kiểm tra tên trường dùng `StringComparer.Ordinal` (phân biệt hoa thường) |
| Truy vấn `{ book(id: 3) { title } }` | Lỗi 400 vì bản tối giản chưa hỗ trợ `book(...)` | `400` `"Truy van can co dang: query { books { id title } }."` | Regex chỉ khớp `books { ... }`, chưa có argument |
| Thân `{ "query": "" }` | Lỗi 400 do chuỗi rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `ExecuteQuery` chặn `string.IsNullOrWhiteSpace` |
| `GET /graphql` | Lỗi 405 vì chỉ mở POST | `405 Method Not Allowed` | Chỉ ánh xạ `app.MapPost("/graphql", ...)` |
| Bỏ header `Content-Type: application/json` | Lỗi 415 | `415 Unsupported Media Type` | Model binding ASP.NET Core yêu cầu `application/json` |
| Tắt máy chủ rồi chạy máy khách | Máy khách báo lỗi kết nối nhưng không văng ngoại lệ chưa xử lý | `Khong ket noi duoc toi may chu http://localhost:5200: No connection could be made...` | Hai tiến trình độc lập; khối `try/catch (HttpRequestException)` bắt lỗi mạng |
