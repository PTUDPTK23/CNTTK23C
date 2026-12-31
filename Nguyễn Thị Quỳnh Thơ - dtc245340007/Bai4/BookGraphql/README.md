# BookGraphql (Phần 2 · Bài 4)

Ví dụ tối giản tự cài đặt 5 bước xử lý của một máy chủ GraphQL (nhận yêu cầu, phân tích cú pháp bằng Regex, kiểm tra lược đồ thu nhỏ, gọi bộ phân giải `ShapeBook`, trả về `{ data, errors }`) và máy khách console dùng `HttpClient` + `JsonElement`.

## Cấu trúc thư mục

- `BookGraphql.slnx`: Solution gồm 2 project
- `src/BookGraphql.Api/Program.cs`: Máy chủ ASP.NET Core Minimal API (cổng `5200`)
- `src/BookGraphql.Client/Program.cs`: Máy khách console gửi 3 truy vấn (`compactQuery`, `fullQuery`, `invalidQuery`)
- `requests.http`: Tập hợp 9 ca kiểm thử HTTP dùng trong VS Code REST Client

## Cách chạy

Terminal 1 (máy chủ):
```powershell
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
```

Terminal 2 (máy khách):
```powershell
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

## Kết quả chạy thật

![Kết quả chạy BookGraphql Client](./images/book-client-run.png)

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "Clean Architecture" },
    { "id": 4, "title": "The Pragmatic Programmer" },
    { "id": 5, "title": "ASP.NET Core in Action" }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth", "author": "Jon Skeet", "year": 2019, "genre": "Programming" },
    ...
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

## Phá thử BookGraphql

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Truy vấn `{ books { Title } }` | 400 báo trường `Title` không hợp lệ | `400` `"Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"` | Danh sách trường được kiểm tra bằng `StringComparer.Ordinal` nên phân biệt hoa thường. |
| Truy vấn `{ book(id: 3) { title } }` | 400 do không khớp mẫu `books { ... }` | `400` `"Truy van can co dang: query { books { id title } }."` | Bản tối giản dùng Regex chỉ nhận `books { ... }`, chưa hỗ trợ `book` hay argument. |
| Gửi thân `{ "query": "" }` | 400 báo truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Bị chặn ngay ở nấc 1 (`string.IsNullOrWhiteSpace(query)`) trong `ExecuteQuery`. |
| Gửi `GET /graphql` | 405 Method Not Allowed | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| Bỏ header `Content-Type` (`text/plain`) | 415 Unsupported Media Type | `415 Unsupported Media Type` | Model binding của ASP.NET Core yêu cầu `application/json` để đọc `GraphqlRequest`. |
| Tắt máy chủ rồi chạy máy khách | Máy khách văng ngoại lệ kết nối hoặc báo lỗi | In `"Loi ket noi: No connection could be made because the target machine actively refused it. (localhost:5200)"` và thoát bình thường | Hai tiến trình độc lập giao tiếp qua HTTP; `try/catch (HttpRequestException)` giúp máy khách không sập. |
