# Bài 4 - BookGraphql và EduSubmit

## Chạy chương trình

Chạy API và client ở hai terminal riêng. Các profile HTTP đã được cấu hình đúng với địa chỉ mà client sử dụng.

### BookGraphql

Từ thư mục `Bai4`:

```powershell
dotnet run --project .\BookGraphql\src\BookGraphql.Api\BookGraphql.Api.csproj
```

Ở terminal thứ hai:

```powershell
dotnet run --project .\BookGraphql\src\BookGraphql.Client\BookGraphql.Client.csproj
```

Client gửi hai truy vấn hợp lệ và một truy vấn có trường `price` không được hỗ trợ tới `/graphql`.

### EduSubmit

Từ thư mục `Bai4`:

```powershell
dotnet run --project .\EduSubmit\src\Submission.GraphqlApi\Submission.GraphqlApi.csproj
```

Ở terminal thứ hai:

```powershell
dotnet run --project .\EduSubmit\src\Submission.GraphqlClient\Submission.GraphqlClient.csproj
```

Các request mẫu bổ sung nằm trong `EduSubmit/src/Submission.GraphqlApi/requests.http`.

## Bảng phá thử

Các dự đoán được ghi trước khi kiểm tra; kết quả dưới đây đã được xác nhận bằng cách gửi request tới API.

### BookGraphql

| Ca | Truy vấn / tình huống | Dự đoán | Kết quả |
|---|---|---|---|
| 1 | Chỉ yêu cầu `id`, `title` | HTTP 200; chỉ có hai trường được chọn | Đúng |
| 2 | Yêu cầu `id`, `title`, `author`, `year`, `genre` | HTTP 200; đủ năm trường | Đúng |
| 3 | Yêu cầu thêm trường không hỗ trợ `price` | HTTP 400; phản hồi có `errors` | Đúng |
| 4 | Truy vấn không có cấu trúc `books { ... }` | HTTP 400; phản hồi có `errors` | Đúng |

### EduSubmit

| Ca | Truy vấn / tình huống | Dự đoán | Kết quả |
|---|---|---|---|
| 1 | `assignments { id title isOpen }` | HTTP 200; trả dữ liệu danh sách sinh viên | Đúng |
| 2 | `assignments { id title dueDate submissionCount }` | HTTP 200; số lượt nộp được tính từ danh sách | Đúng |
| 3 | `assignments { description }` | HTTP 200; trả trường `description` | Đúng |
| 4 | `assignments { id id title }` | HTTP 200; trường trùng được rút gọn | Đúng |
| 5 | Chuỗi truy vấn rỗng | HTTP 400; có thông báo lỗi | Đúng |
| 6 | Truy vấn không có cấu trúc `assignments { ... }` | HTTP 400; có thông báo lỗi | Đúng |
| 7 | Yêu cầu trường không hỗ trợ `score` | HTTP 400; có thông báo lỗi | Đúng |
| 8 | Yêu cầu trường không hỗ trợ `maxPoints` | HTTP 400; có thông báo lỗi | Đúng |

Ảnh kết quả BookGraphql có trong [README của client](BookGraphql/src/BookGraphql.Client/README).
