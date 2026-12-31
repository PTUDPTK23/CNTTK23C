# Bài 4 – REST API và GraphQL

## 1. Thông tin sinh viên

- **Họ và tên:** Hoàng Trung Kiên
- **Mã sinh viên:** dtc245200484
- **Lớp:** CNTTK23C

## 2. Giới thiệu

Bài tập xây dựng ứng dụng BookGraphql sử dụng .NET 10, gồm hai project:

- **BookGraphql.Api:** Xây dựng API nhận và xử lý truy vấn GraphQL.
- **BookGraphql.Client:** Ứng dụng Console gửi truy vấn đến API và hiển thị kết quả.

Mục tiêu của bài tập là tìm hiểu cách xây dựng một GraphQL server đơn giản, cách Client lựa chọn các trường dữ liệu cần lấy và cách API xử lý các truy vấn không hợp lệ.

## 3. Công nghệ sử dụng

- C#
- .NET 10
- ASP.NET Core Minimal API
- HttpClient
- System.Text.Json
- Regular Expressions (Regex)

## 4. Cấu trúc dự án

```text
BookGraphql/
├── src/
│   ├── BookGraphql.Api/
│   │   ├── Program.cs
│   │   ├── schema.graphql
│   │   ├── requests.http
│   │   └── BookGraphql.Api.csproj
│   └── BookGraphql.Client/
│       ├── Program.cs
│       └── BookGraphql.Client.csproj
├── screenshots/
│   ├── api-running.png
│   ├── query-compact.png
│   ├── query-error.png
│   └── query-full.png
└── README.md
```

## 5. Chức năng

- Khởi tạo danh sách 5 cuốn sách mẫu.
- Xây dựng endpoint GET `/` để kiểm tra trạng thái API.
- Xây dựng endpoint POST `/graphql` để nhận truy vấn GraphQL.
- Phân tích các trường được yêu cầu bằng Regex.
- Kiểm tra các trường GraphQL có được hỗ trợ hay không.
- Chỉ trả về những trường mà Client yêu cầu.
- Sử dụng Resolver để tạo dữ liệu trả về.
- Trả về dữ liệu trong `data` khi truy vấn hợp lệ.
- Trả về thông báo trong `errors` khi truy vấn không hợp lệ.
- Client đọc mã trạng thái HTTP và nội dung lỗi trước khi sử dụng dữ liệu.

## 6. Cách chạy chương trình

### Bước 1: Build dự án

Mở Terminal tại thư mục `BookGraphql` và chạy:

```bash
dotnet build
```

### Bước 2: Chạy API

```bash
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
```

API chạy tại địa chỉ:

```text
http://localhost:5200
```

Endpoint GraphQL:

```text
http://localhost:5200/graphql
```

### Bước 3: Chạy Client

Mở Terminal thứ hai tại thư mục `BookGraphql` và chạy:

```bash
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

Client sẽ gửi các truy vấn đến API và hiển thị kết quả trả về.

## 7. Các truy vấn GraphQL

### 7.1. Truy vấn rút gọn

Client chỉ yêu cầu một số trường cần thiết:

```graphql
{
  books {
    id
    title
  }
}
```

Kết quả trả về chỉ bao gồm `id` và `title` của các cuốn sách.

### 7.2. Truy vấn đầy đủ

Client yêu cầu nhiều trường hơn:

```graphql
{
  books {
    id
    title
    author
    year
    genre
  }
}
```

Kết quả trả về bao gồm các trường được yêu cầu.

### 7.3. Truy vấn có trường không hợp lệ

```graphql
{
  books {
    id
    title
    price
  }
}
```

Trường `price` không nằm trong danh sách trường được hỗ trợ nên API trả về lỗi HTTP 400.

## 8. Thí nghiệm phá thử BookGraphql

Mục đích của phần này là kiểm tra khả năng xử lý các truy vấn không hợp lệ của API.

| STT | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích |
|---|---|---|---|---|
| 1 | Truy vấn `{ books { Title } }` | HTTP 400 | Điền sau khi chạy | Trường `Title` không được hỗ trợ vì tên trường phân biệt hoa thường |
| 2 | Truy vấn `{ book(id: 3) { title } }` | HTTP 400 | Điền sau khi chạy | Bản GraphQL tối giản chưa hỗ trợ argument và truy vấn `book` |
| 3 | Gửi truy vấn rỗng | HTTP 400 | Điền sau