# BookGraphql — Phần 2 (Slides 32–49)

Ví dụ luyện tập tự tay xây dựng máy chủ và máy khách GraphQL tối giản bằng ASP.NET Core Minimal API (`.NET`), không dùng gói NuGet GraphQL ngoài.

## Cấu trúc thư mục

```text
BookGraphql/
├─ BookGraphql.slnx
├─ requests.http
├─ README.md
└─ src/
   ├─ BookGraphql.Api/       (máy chủ, cổng 5200)
   └─ BookGraphql.Client/    (máy khách console)
```

## Lược đồ SDL ↔ `record Book`

```graphql
type Book {
  id: ID!
  title: String!
  author: String!
  year: Int
  genre: String
}

type Query {
  books: [Book!]!
}
```

Ánh xạ sang `record Book(int Id, string Title, string Author, int Year, string Genre);`:
- `id: ID!` ↔ `int Id`
- `title: String!` ↔ `string Title`
- `author: String!` ↔ `string Author`
- `year: Int` ↔ `int Year`
- `genre: String` ↔ `string Genre`
- `books: [Book!]!` ↔ `List<Book> books`

## Cách chạy (hai tiến trình)

Terminal 1 (máy chủ):

```powershell
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
```

Terminal 2 (máy khách):

```powershell
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

Hoặc gửi từng ca kiểm thử trong `requests.http` bằng REST Client trong VS Code (9 ca kiểm thử).

## Kết quả chạy

Chạy thật `BookGraphql.Client` kết nối tới `http://localhost:5200`:

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    {
      "id": 1,
      "title": "C# in Depth"
    },
    {
      "id": 2,
      "title": "Designing Data-Intensive Applications"
    },
    {
      "id": 3,
      "title": "ASP.NET Core in Action"
    },
    {
      "id": 4,
      "title": "Distributed Systems"
    },
    {
      "id": 5,
      "title": "Clean Code"
    }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    {
      "id": 1,
      "title": "C# in Depth",
      "author": "Jon Skeet",
      "year": 2019,
      "genre": "Programming"
    },
    {
      "id": 2,
      "title": "Designing Data-Intensive Applications",
      "author": "Martin Kleppmann",
      "year": 2017,
      "genre": "Architecture"
    },
    {
      "id": 3,
      "title": "ASP.NET Core in Action",
      "author": "Andrew Lock",
      "year": 2023,
      "genre": "Web"
    },
    {
      "id": 4,
      "title": "Distributed Systems",
      "author": "Maarten van Steen",
      "year": 2017,
      "genre": "Architecture"
    },
    {
      "id": 5,
      "title": "Clean Code",
      "author": "Robert C. Martin",
      "year": 2008,
      "genre": "Programming"
    }
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

## Phá thử BookGraphql

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
| --- | --- | --- | --- |
| Truy vấn `{ books { Title } }` | 400 vì `Title` viết hoa đầu, không khớp `title` | `400 Bad Request`: `{"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"]}` | Tên trường phân biệt hoa thường (`StringComparer.Ordinal`). |
| Truy vấn `{ book(id: 3) { title } }` | 400 vì bản tối giản chỉ nhận `books { ... }` | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { books { id title } }."]}` | Regex `ParseBookFields` chỉ tìm `books { ... }`, chưa hỗ trợ `book` và argument. |
| Thân `{ "query": "" }` | 400 báo truy vấn rỗng | `400 Bad Request`: `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Nấc 1 của `ExecuteQuery` (`string.IsNullOrWhiteSpace(query)`). |
| `GET /graphql` | 405 Method Not Allowed | `405 Method Not Allowed` | Chỉ ánh xạ `app.MapPost("/graphql", ...)`, không có `MapGet("/graphql", ...)`. |
| Bỏ header `Content-Type` | 415 Unsupported Media Type | `415 Unsupported Media Type` | Model binding từ JSON body của ASP.NET Core yêu cầu `Content-Type: application/json`. |
| Tắt máy chủ rồi chạy máy khách | Lỗi kết nối `HttpRequestException` | `HttpRequestException: No connection could be made because the target machine actively refused it. (localhost:5200)` | Hai tiến trình độc lập; máy chủ chưa mở cổng `5200` nên kết nối bị từ chối, máy khách bắt ngoại lệ và báo lỗi gọn. |

## Luyện tập PI 4.2 (Slides 47–48)

Truy vấn cho 3 màn hình của `BookGraphql` mở rộng:

1. **Màn hình "Kệ sách Web"** (argument viết thẳng):

```graphql
query {
  books(genre: "Web") {
    title
  }
}
```

2. **Màn hình chi tiết** (dùng variable):

```graphql
query ChiTiet($id: ID!) {
  book(id: $id) {
    title
    author
    year
  }
}
```

Kèm `variables`:

```json
{ "id": "3" }
```

3. **Nút "Thêm sách"** (mutation):

```graphql
mutation {
  addBook(title: "Clean Architecture", author: "Robert C. Martin") {
    id
    title
  }
}
```
