# BookGraphql

Bài thực hành REST/GraphQL tối giản bằng .NET Minimal API, không dùng thư viện GraphQL bên ngoài. Solution gồm `BookGraphql.Api` (cổng `5200`) và `BookGraphql.Client`.

> Đối chiếu tài liệu: PDF `Bai4_REST-va-GraphQL.pdf` có trong `Downloads` trên máy thực hành nhưng không nằm trong workspace nên không thể trích nguyên văn các slide/ảnh. Cài đặt dưới đây bám theo phạm vi và yêu cầu Slide 30–41, PI 4.2 đã nêu trong đề bài; các truy vấn mở rộng ở PI 4.2 là lời giải thiết kế, không phải tính năng mà executor tối giản này hỗ trợ.

## Cấu trúc và chạy

```text
BookGraphql/
├── BookGraphql.sln
├── BookGraphql.Api/
│   └── Program.cs
├── BookGraphql.Client/
│   └── Program.cs
└── requests.http
```

Yêu cầu .NET 10 SDK. Tại thư mục `BookGraphql`:

```powershell
dotnet build BookGraphql.sln
dotnet run --project BookGraphql.Api
```

Trong terminal thứ hai:

```powershell
dotnet run --project BookGraphql.Client
```

API lắng nghe `http://localhost:5200`. `GET /` trả tên dịch vụ và đường dẫn GraphQL. `POST /graphql` nhận JSON `{ "query": "..." }`. Query hợp lệ trả HTTP 200 với `data`; query rỗng, sai cấu trúc hoặc trường không hỗ trợ trả HTTP 400 với `errors`. Request không có JSON `Content-Type` trả HTTP 415.

Kết quả chạy Client đã kiểm chứng: lần lượt HTTP 200 (chỉ `id`, `title`), HTTP 200 (đủ năm trường), và HTTP 400 (`price` nằm trong `errors`). Các request kiểm thử cũng xác nhận GET `/` là 200, GET `/graphql` là 405 và POST thiếu `Content-Type` là 415.

### SDL mục tiêu

```graphql
type Book {
  id: Int!
  title: String!
  author: String!
  year: Int!
  genre: String!
}

type Query {
  books: [Book!]!
}
```

`Book` là record 5 trường; API dùng 5 sách mẫu trong bộ nhớ. `ParseBookFields` dùng Regex tìm trường trong `books { ... }`; `ShapeBook` chỉ đưa các trường được chọn vào kết quả. Đây là parser/executor tối giản cho thực hành, không phải một triển khai đầy đủ đặc tả GraphQL.

### Tám bước thực hiện (Slide 31–40)

1. Tạo solution `BookGraphql` và project API/Client.
2. Định nghĩa record `Book` với năm thuộc tính và khởi tạo năm cuốn sách mẫu.
3. Thêm `POST /graphql`, nhận `GraphqlRequest` và chuẩn hóa kết quả thành `data` hoặc `errors`.
4. Dùng `ParseBookFields`/Regex đọc selection `books`.
5. Kiểm tra query rỗng, selection rỗng và field ngoài whitelist.
6. Dùng `ShapeBook` như resolver mức đối tượng, chỉ chọn field đã yêu cầu.
7. Kiểm tra các ca bằng [requests.http](./requests.http).
8. Dùng Client với `HttpClient`, `JsonElement` và ba query cho kết quả hợp lệ rút gọn, hợp lệ đầy đủ, lỗi `price`.

## Kiểm thử bằng REST Client

Mở [requests.http](./requests.http) trong VS Code có extension REST Client, chạy API rồi gửi từng request. Tệp gồm GET `/`, query hợp lệ gọn/đầy đủ, trường lạ, query rỗng, selection rỗng, sai hoa-thường, GET `/graphql` và POST thiếu `Content-Type`.

Kết quả mong đợi khi chạy:

| Ca | HTTP | Hình dạng phản hồi |
|---|---:|---|
| `GET /` | 200 | `service`, `graphqlEndpoint` |
| `{ books { id title } }` | 200 | `data.books`, mỗi sách chỉ có `id`, `title` |
| đủ 5 trường | 200 | `data.books` đủ `id`, `title`, `author`, `year`, `genre` |
| `price` | 400 | `errors` báo trường không hỗ trợ |
| query rỗng / `{ books { } }` | 400 | `errors` giải thích query/selection không hợp lệ |
| `Title` | 400 | `errors`; tên trường GraphQL phân biệt hoa-thường |
| `GET /graphql` | 405 | method không được hỗ trợ |
| POST không có `Content-Type` | 415 | media type không hỗ trợ |

## Bảng phá thử (Slide 40–41)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Gửi `{ books { Title } }` | HTTP 400, có `errors` | HTTP 400, `Unsupported book field(s): Title.` | Parser giữ nguyên chữ hoa; SDL chỉ có `title` viết thường. |
| Gửi `{ book(id: 3) { title } }` | HTTP 400, có `errors` | HTTP 400, `Expected a books { ... } selection.` | Bản thực hành chỉ hỗ trợ root field `books`, chưa triển khai `book(id: ...)`. |
| POST thân `{ "query": "" }` | HTTP 400, có `errors` | HTTP 400, `Query must not be empty.` | Query rỗng bị chặn ở nấc kiểm tra đầu tiên. |
| Gọi `GET /graphql` | HTTP 405 | HTTP 405 | Endpoint chỉ khai báo POST. |
| Bỏ `Content-Type` | HTTP 415 | HTTP 415 | Request không khai báo JSON bị từ chối trước khi đọc body. |
| Tắt API rồi chạy Client | Báo lỗi kết nối rõ ràng, không in kết quả thành công giả | Client in `Không thể kết nối BookGraphql.Api: ...` và đặt exit code 1 cho lần gọi lỗi | `HttpRequestException` được xử lý riêng; chạy client khi API hoạt động sẽ in lần lượt 200, 200 và 400. |

## Luyện tập PI 4.2 — lời giải mở rộng

Các truy vấn sau minh họa cú pháp/schema cần bổ sung nếu mở rộng executor. Chúng **không chạy được** với API Slide 30–40 hiện tại vì API hiện chỉ có `books` dạng danh sách và chưa hỗ trợ arguments, variables, `book`, hay mutation.

### A. Kệ sách Web — truyền argument trực tiếp, chỉ lấy `title`

```graphql
query {
  books(shelf: "Kệ sách Web") {
    title
  }
}
```

Schema cần thêm argument `shelf` (hoặc dùng đúng tên argument trong đề gốc) và resolver lọc theo kệ. Chỉ khai báo argument ở query mà không thêm vào schema/resolver sẽ không lọc dữ liệu.

### B. Màn hình chi tiết — variable `$id: ID!`

```graphql
query BookDetail($id: ID!) {
  book(id: $id) {
    title
    author
    year
  }
}
```

Variables:

```json
{
  "id": "3"
}
```

`ID!` bắt buộc phải được truyền; cần resolver `book(id:)` trả một sách, thay vì dùng field danh sách `books`.

### C. Mutation thêm sách và nhận `id`, `title`

```graphql
mutation {
  addBook(input: {
    title: "Clean Architecture"
    author: "Robert C. Martin"
  }) {
    id
    title
  }
}
```

Schema cần khai báo `Mutation`/`addBook` và input phù hợp. Lỗi thường gặp: gửi `mutation` tới executor chỉ hiểu query; dùng sai tên trường/argument; thiếu trường bắt buộc; nhầm `book` với `books`; sai hoa-thường; khai báo `$id: ID!` nhưng không gửi variables. Trong GraphQL đầy đủ, validation báo lỗi trước khi gọi resolver.

## Nộp bài và commit

Chỉ đưa nội dung `Bai4/BookGraphql` vào PR (có thể bao gồm `.gitignore` ở cấp `Bai4`). PR dùng tên **`Bai4 - MSSV - Họ tên`**, thay MSSV/họ tên thật. Nếu yêu cầu ít nhất 8 commit, có thể chia theo các mốc sau; đây là hướng dẫn, không phải lịch sử commit đã tạo:

1. `Bai4 - B1: Tạo solution và project API, Client`
2. `Bai4 - B2: Khai báo Book và dữ liệu mẫu`
3. `Bai4 - B3: Thêm POST /graphql và phản hồi lỗi`
4. `Bai4 - B4: Parse danh sách trường bằng Regex`
5. `Bai4 - B5: Thêm kiểm tra và ShapeBook resolver`
6. `Bai4 - B6: Tạo REST Client requests.http`
7. `Bai4 - B7: Viết client HttpClient và JsonElement`
8. `Bai4 - B8: Bổ sung bảng phá thử, PI 4.2 và README`
