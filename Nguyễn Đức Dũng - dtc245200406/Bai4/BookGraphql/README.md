# Bài 4 - BookGraphql

GraphQL tối giản được cài đặt trực tiếp bằng ASP.NET Core Minimal API, không dùng thư viện GraphQL bên ngoài. Dữ liệu sách được lưu trong bộ nhớ và máy chủ chỉ trả về các trường được chọn.

## Chạy API và Client

Yêu cầu .NET 10 SDK. Mở hai terminal tại thư mục `Bai4/BookGraphql`:

**Terminal 1 - API**

```powershell
dotnet run --project .\src\BookGraphql.Api\BookGraphql.Api.csproj
```

API lắng nghe tại `http://localhost:5200`. Kiểm tra dịch vụ bằng `GET /`; endpoint GraphQL là `POST /graphql`.

**Terminal 2 - Client**

```powershell
dotnet run --project .\src\BookGraphql.Client\BookGraphql.Client.csproj
```

Client lần lượt gửi truy vấn rút gọn, truy vấn đầy đủ và truy vấn chứa trường không hỗ trợ. Kết quả mẫu (nội dung sách được rút gọn):

```text
Truy van rut gon - HTTP 200 OK
{"books":[{"id":1,"title":"C# in Depth"},{"id":2,"title":"Designing Data-Intensive Applications"},{"id":3,"title":"The Pragmatic Programmer"},{"id":4,"title":"Clean Code"},{"id":5,"title":"Refactoring"}]}
Truy van day du - HTTP 200 OK
{"books":[{"id":1,"title":"C# in Depth","author":"Jon Skeet","year":2019,"genre":"Programming"},{"id":2,"title":"Designing Data-Intensive Applications","author":"Martin Kleppmann","year":2017,"genre":"Technology"},{"id":3,"title":"The Pragmatic Programmer","author":"David Thomas and Andrew Hunt","year":2019,"genre":"Programming"},{"id":4,"title":"Clean Code","author":"Robert C. Martin","year":2008,"genre":"Programming"},{"id":5,"title":"Refactoring","author":"Martin Fowler","year":2018,"genre":"Software Engineering"}]}
Truy van loi - HTTP 400 BadRequest
Errors: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

Các request mẫu có thể chạy từ REST Client trong VS Code bằng cách mở [`requests.http`](./requests.http).

## Phá thử

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Gửi `{ books { id title } }` | 200; mỗi sách chỉ có `id`, `title` | 200; dữ liệu chỉ chứa hai trường | Máy chủ định hình mỗi sách theo các trường đã yêu cầu. |
| Gửi `{ books { id price } }` | 400 và nêu `price` | 400; lỗi `Truong khong ho tro: price...` | Danh sách trường hỗ trợ được kiểm tra phân biệt hoa thường. |
| Gửi query rỗng | 400 và thông báo query không được rỗng | 400; `Truy van GraphQL khong duoc rong.` | Query rỗng được xác thực trước khi phân tích cú pháp. |
| Gửi `{ books { Title } }` | 400 vì sai chữ hoa | 400; trường `Title` không được hỗ trợ | Chỉ `title` viết thường là tên trường hợp lệ. |
| Gọi `GET /graphql` | 405 Method Not Allowed | 405 | Endpoint này chỉ khai báo phương thức POST. |
| POST JSON nhưng thiếu `Content-Type` | 415 Unsupported Media Type | 415 | ASP.NET Core không bind body JSON khi thiếu media type phù hợp. |

## Cấu trúc và cách hoạt động

- `src/BookGraphql.Api`: Minimal API, dữ liệu mẫu, bộ phân tích trường bằng `Regex`, kiểm tra truy vấn và tạo response.
- `src/BookGraphql.Client`: Console App dùng `HttpClient`, `System.Text.Json` và raw string literal cho ba truy vấn.
- `GraphqlResponse` có `Data`, `Errors` và `HasErrors`; `HasErrors` bị loại khỏi JSON bằng `[JsonIgnore]`.
- Các lỗi GraphQL được trả với HTTP 400. Client đọc `Errors` và tiếp tục bình thường thay vì ném lỗi với status code 400.
- `requests.http` bao gồm các trường hợp thành công, query không hợp lệ, sai method và thiếu content type.
