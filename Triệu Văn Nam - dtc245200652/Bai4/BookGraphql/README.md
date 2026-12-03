# BookGraphql – Bài 4 (Phần 2: Kỹ thuật lập trình cơ bản với GraphQL)

- **Sinh viên:** Triệu Văn Nam – `dtc245200652`
- **Lớp:** CNTT K23C
- **Cổng máy chủ:** `http://localhost:5200`

## 1. Cấu trúc thư mục

```text
BookGraphql/
├─ BookGraphql.slnx
├─ requests.http
├─ README.md
└─ src/
   ├─ BookGraphql.Api/       (máy chủ Minimal API, cổng 5200)
   └─ BookGraphql.Client/    (máy khách console dùng HttpClient + JsonElement)
```

## 2. Cách chạy

Mở 2 terminal tại thư mục `BookGraphql/`:

- **Terminal 1 – Máy chủ:**
  ```powershell
  dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
  ```
- **Terminal 2 – Máy khách:**
  ```powershell
  dotnet run --project src/BookGraphql.Client -- http://localhost:5200
  ```
- Hoặc kiểm thử từng ca bằng file [`requests.http`](./requests.http) (9 ca: `GET /`, 2 truy vấn hợp lệ, trường lạ, truy vấn rỗng, sai hoa thường, argument, `GET /graphql`, thiếu `Content-Type`).

## 3. Kết quả chạy thật

- `GET http://localhost:5200/` trả `200 OK`:
  ```json
  {"service":"BookGraphqlApi","graphqlEndpoint":"/graphql","bookCount":5}
  ```
- Máy khách gửi 3 truy vấn tới cùng điểm cuối `POST /graphql`:

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "Clean Architecture" },
    { "id": 4, "title": "The Pragmatic Programmer" },
    { "id": 5, "title": "Building Microservices" }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth", "author": "Jon Skeet", "year": 2019, "genre": "Programming" },
    { "id": 2, "title": "Designing Data-Intensive Applications", "author": "Martin Kleppmann", "year": 2017, "genre": "Architecture" },
    { "id": 3, "title": "Clean Architecture", "author": "Robert C. Martin", "year": 2017, "genre": "Architecture" },
    { "id": 4, "title": "The Pragmatic Programmer", "author": "Andrew Hunt, David Thomas", "year": 2019, "genre": "Programming" },
    { "id": 5, "title": "Building Microservices", "author": "Sam Newman", "year": 2021, "genre": "Distributed Systems" }
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

## 4. Bảng Phá thử (dự đoán trước khi chạy)

| # | Thao tác | Dự đoán trước khi chạy | Kết quả thật (đã chạy) | Giải thích |
|---|---|---|---|---|
| 1 | `POST /graphql` với `{ books { Title } }` | Lỗi 400 vì `Title` viết hoa chữ đầu, khác tên trường `title` trong lược đồ | `400 Bad Request` — `{"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"]}` | Kiểm tra trường dùng `StringComparer.Ordinal` nên phân biệt hoa–thường. |
| 2 | `POST /graphql` với `{ book(id: 3) { title } }` | Lỗi 400 vì parser tối giản chỉ tìm `books { ... }` và chưa hỗ trợ argument | `400 Bad Request` — `{"data":null,"errors":["Truy van can co dang: query { books { id title } }."]}` | Regex không khớp `book(id: 3)` nên `ParseBookFields` trả danh sách rỗng và bị chặn ở nấc 2. |
| 3 | `POST /graphql` với `{"query": ""}` | Lỗi 400 báo truy vấn rỗng | `400 Bad Request` — `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Bị chặn ngay ở nấc 1 (`string.IsNullOrWhiteSpace(query)`). |
| 4 | `GET /graphql` | Lỗi 405 vì máy chủ chỉ ánh xạ `MapPost("/graphql")` | `405 Method Not Allowed` | Điểm cuối `/graphql` chỉ nhận phương thức `POST`. |
| 5 | `POST /graphql` thiếu `Content-Type: application/json` (gửi `text/plain`) | Lỗi 415 do model binding yêu cầu JSON | `415 Unsupported Media Type` | ASP.NET Core Minimal API từ chối body không phải `application/json` khi bind vào `GraphqlRequest`. |
| 6 | Tắt máy chủ rồi chạy `BookGraphql.Client` | Máy khách báo lỗi kết nối nhưng không văng exception sập chương trình | `Loi mang khi goi http://localhost:5200/: No connection could be made because the target machine actively refused it. (localhost:5200)` | Hai tiến trình độc lập; `try/catch (HttpRequestException)` bắt lỗi mạng và in thông báo an toàn. |
