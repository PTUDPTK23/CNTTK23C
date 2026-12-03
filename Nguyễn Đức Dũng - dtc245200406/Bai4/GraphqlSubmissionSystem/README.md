# Bài 4 - EduSubmit GraphQL

Ứng dụng mô phỏng API bài tập EduSubmit bằng ASP.NET Core Minimal API, không dùng thư viện GraphQL bên ngoài. API cung cấp song song REST và một GraphQL executor nhỏ tự phân tích các selection field bằng `Regex`. Dữ liệu nằm trong bộ nhớ; `maxPoints` được đưa vào model và truy vấn theo yêu cầu Bài tập 1.

## 1. Hướng dẫn chạy & kết quả chạy

Yêu cầu .NET 10 SDK. Mở hai terminal tại `Bai4/GraphqlSubmissionSystem`.

**Terminal 1 - API**

```powershell
dotnet run --project .\src\Submission.GraphqlApi\Submission.GraphqlApi.csproj
```

API chạy tại `http://localhost:5000`. REST trả danh sách đầy đủ tại `/api/assignments`; GraphQL nhận POST tại `/graphql`.

**Terminal 2 - Client**

```powershell
dotnet run --project .\src\Submission.GraphqlClient\Submission.GraphqlClient.csproj
```

Client gửi query gọn cho sinh viên, query dashboard cho giảng viên, query lỗi `score`, rồi lấy response REST và GraphQL để đo số byte UTF-8. Kết quả mẫu (số byte thay đổi theo JSON/serialization):

```text
Danh sach cho sinh vien - HTTP 200 OK
{"assignments":[{"id":1,"title":"Bai tap REST API","isOpen":true},{"id":2,"title":"Bai tap SignalR","isOpen":true},{"id":3,"title":"Bai tap GraphQL","isOpen":false}]}
Bang dieu khien giang vien - HTTP 200 OK
{"assignments":[{"id":1,"title":"Bai tap REST API","dueDate":"2026-03-15","submissionCount":2,"maxPoints":10},{"id":2,"title":"Bai tap SignalR","dueDate":"2026-04-15","submissionCount":1,"maxPoints":10},{"id":3,"title":"Bai tap GraphQL","dueDate":"2026-05-15","submissionCount":0,"maxPoints":10}]}
Truy van loi - HTTP 400 BadRequest
Errors: Truong khong ho tro: score

So sanh kich thuoc response (UTF-8)
API          |  So byte
-------------+---------
REST         |      634
GraphQL      |      189
```

Kết quả trên được đo từ response body UTF-8 ở lần chạy kiểm chứng; số byte có thể thay đổi nếu dữ liệu mẫu thay đổi. REST trả toàn bộ thuộc tính của assignment và submission; GraphQL chỉ trả các trường `id`, `title`, `isOpen`, nên response GraphQL nhỏ hơn trong lần đo này. `requests.http` chứa tám request kiểm thử.

## 2. Thiết kế - 5 câu hỏi GraphQL cho EduSubmit

### (1) Màn hình cần trường nào?

- **Danh sách bài tập sinh viên:** `id`, `title`, `isOpen` để hiển thị danh sách và trạng thái có thể nộp.
- **Dashboard giảng viên:** `id`, `title`, `dueDate`, `submissionCount`, `maxPoints` để theo dõi hạn nộp, số lượt nộp và thang điểm.
- Các màn hình khác có thể chọn `description`; schema hỗ trợ các trường đó mà không bắt mọi màn hình tải toàn bộ dữ liệu.

### (2) Kiểu và quan hệ SDL?

Một schema GraphQL thực tế có thể mô tả dữ liệu như sau:

```graphql
type Submission {
  studentCode: String!
  status: String!
}

type Assignment {
  id: Int!
  title: String!
  description: String!
  dueDate: String!
  isOpen: Boolean!
  maxPoints: Int!
  submissionCount: Int!
  submissions: [Submission!]!
}

type Query {
  assignments: [Assignment!]!
}
```

`Assignment` có nhiều `Submission`. Bài thực hành này chỉ hỗ trợ selection các scalar field đã nêu; `submissions` không thuộc danh sách trường GraphQL được executor hỗ trợ.

### (3) Điểm vào ở đâu?

Điểm vào đọc là `Query.assignments`, được ánh xạ thành HTTP `POST /graphql`. API cũng có `GET /` để xem thông tin dịch vụ và `GET /api/assignments` làm endpoint REST đối chiếu.

### (4) Resolver lấy dữ liệu từ đâu?

Trong bản thực hành, danh sách `Assignment` và `Submission` là dữ liệu mẫu trong bộ nhớ được khởi tạo khi ứng dụng chạy. `SimpleGraphqlExecutor` giữ tham chiếu chỉ đọc tới danh sách đó; một truy vấn hợp lệ chiếu từng assignment thành dictionary chọn lọc. Có thể thay nguồn này bằng repository/database trong hệ thống thực tế mà không đổi lựa chọn field phía client.

### (5) Xử lý lỗi và giới hạn thế nào?

Query null/rỗng, sai cấu trúc hoặc chứa tên field không hỗ trợ đều trả HTTP 400 kèm `Errors`. Các field được so khớp ordinal, phân biệt hoa thường; API không thực thi GraphQL tổng quát, alias, arguments, nested selection hay mutation. Một hệ thống production cần parser/schema chuẩn, giới hạn độ sâu/độ phức tạp, xác thực/ủy quyền, validation kiểu và thông báo lỗi phù hợp, cùng pagination/timeouts và giới hạn kích thước request.

## 3. Giải thích kỹ thuật

- **Vì sao dùng `Dictionary<string, object?>` để định hình response?** Mỗi phần tử chỉ chứa đúng các khóa mà client yêu cầu, do đó response tránh gửi những thuộc tính không cần thiết. `System.Text.Json` serialize dictionary thành JSON object; các giá trị vẫn giữ kiểu runtime như số, chuỗi và boolean.
- **`maxPoints` (Bài tập 1):** Được thêm vào `Assignment`, dữ liệu mẫu, tập field hỗ trợ, ánh xạ `ShapeAssignment` và query dashboard. Giá trị mẫu cho cả ba bài tập là `10`.
- **Trường tính toán:** `submissionCount` được resolver tính từ `assignment.Submissions.Count`; ngày hạn được chuẩn hóa thành chuỗi `yyyy-MM-dd`.
- **Phân tích query:** `Regex` lấy selection trong `assignments { ... }`; khoảng trắng được chuẩn hóa, field trùng bị loại bỏ, và danh sách hợp lệ được kiểm tra với `StringComparer.Ordinal`.
- **Đo payload:** Client đếm byte UTF-8 của raw response body nhận từ REST và GraphQL qua `Encoding.UTF8.GetByteCount`. So sánh này bao gồm cấu trúc response JSON (GraphQL có wrapper `data`) và là phép đo payload response, không bao gồm header HTTP.
- **Client xử lý lỗi:** Với HTTP 400, client đọc `Errors`, in ra và tiếp tục đến bước so sánh kích thước; chỉ response lỗi ngoài dự kiến được in nguyên nội dung.
