# Bài 4: Các kiểu API phía máy khách – REST và GraphQL (EduSubmit)

- **Sinh viên thực hiện:** `[Điền Họ và tên]`
- **MSSV:** `[Điền MSSV]`
- **Thư mục nộp bài:** `bai4/GraphqlSubmissionSystem`

---

## 1. Hướng dẫn chạy nhanh

Mở 2 cửa sổ Terminal tại thư mục `bai4/GraphqlSubmissionSystem`:

**Terminal 1 – Chạy máy chủ GraphQL API:**
```powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

**Terminal 2 – Chạy máy khách Console:**
```powershell
dotnet run --project src/Submission.GraphqlClient http://localhost:5000
```

Ngoài ra, có thể chạy trực tiếp 9 ca kiểm thử trong tệp `requests.http` bằng tiện ích REST Client trên VS Code.

---

## 2. Thiết kế GraphQL cho EduSubmit (5 câu hỏi thiết kế)

1. **Màn hình cần trường nào?**
   - Màn hình danh sách bài tập (Sinh viên): `id`, `title`, `isOpen`.
   - Màn hình bảng điều khiển (Giảng viên): `id`, `title`, `dueDate`, `maxPoints`, `submissionCount`.
2. **Kiểu và quan hệ là gì?**
   - Kiểu `Assignment` gồm: `id: ID!`, `title: String!`, `description: String`, `dueDate: String!`, `isOpen: Boolean!`, `maxPoints: Int!`, `submissionCount: Int!`.
   - Quan hệ: Một `Assignment` có danh sách nhiều `Submission` (`studentCode`, `status`).
3. **Điểm vào (Entry point) ở đâu?**
   - Điểm vào đọc dữ liệu nằm tại `Query.assignments` thông qua duy nhất một điểm cuối HTTP `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - Các trường `id`, `title`, `description`, `isOpen`, `maxPoints` đọc trực tiếp từ thuộc tính của đối tượng `Assignment` trong bộ nhớ.
   - Trường `dueDate` định dạng từ `DateOnly` sang chuỗi chuẩn `yyyy-MM-dd`.
   - Trường `submissionCount` là trường tính toán động từ `assignment.Submissions.Count`.
5. **Lỗi và giới hạn xử lý thế nào?**
   - Truy vấn rỗng, sai cú pháp khung `assignments { ... }`, hoặc yêu cầu trường không nằm trong lược đồ đều bị chặn trước khi đọc dữ liệu và trả về mã `400 Bad Request` kèm mảng `errors`. Truy vấn hợp lệ trả về `200 OK` kèm `data`.

---

## 3. Giải thích kỹ thuật

- **Vì sao phía máy chủ dùng `Dictionary<string, object?>`?**
  Hình dạng JSON phản hồi của GraphQL thay đổi động tùy theo danh sách trường mà máy khách yêu cầu. Nếu dùng `record` hoặc `class` cố định, các trường không được yêu cầu vẫn bị tuần tự hóa thành `null`, gây dư thừa dữ liệu. Sử dụng `Dictionary<string, object?>` đảm bảo chỉ các khóa thực sự được hỏi mới xuất hiện trong JSON trả về.
- **Vì sao phía máy khách dùng `JsonElement`?**
  Máy khách gửi nhiều truy vấn với cấu trúc trường khác nhau tới cùng một điểm cuối `/graphql` nên hình dạng dữ liệu trả về thay đổi theo từng màn hình. Dùng `JsonElement` giúp phân tích linh hoạt kết quả mà không cần khai báo nhiều lớp DTO cứng nhắc cho từng truy vấn.
- **Chọn REST hay GraphQL cho EduSubmit?**
  EduSubmit nên kết hợp cả hai: giữ **REST** cho các thao tác cốt lõi theo tài nguyên (tạo bài tập, nộp bài, tải tệp, tận dụng bộ nhớ đệm HTTP) vì hợp đồng rõ ràng và đơn giản; sử dụng **GraphQL** cho các màn hình tổng hợp nhiều thông tin (như bảng điều khiển giảng viên hoặc ứng dụng di động sinh viên) nhằm tránh truy xuất thừa (over-fetching) và giảm số lượt gọi mạng (under-fetching).

---

## 4. Bảng thí nghiệm phá thử (Testing)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Gửi `{ assignments { Title } }` (viết hoa chữ T) | Báo lỗi 400 do sai tên trường | `400 Bad Request`: `"Truong khong ho tro: Title."` | Hệ thống kiểm tra tên trường có phân biệt chữ hoa/thường (`StringComparer.Ordinal`). |
| Gửi truy vấn lồng `{ assignments { title submissions { status } } }` | Báo lỗi 400 do chưa hỗ trợ lồng | `400 Bad Request`: `"Truy van can co dang: query { assignments { id title } }."` | Bộ phân tích Regex tối giản chỉ khớp một cấp ngoặc nhọn `{ ... }`, chưa hỗ trợ đệ quy lồng nhau. |
| Gửi trùng trường `{ assignments { id id title } }` | Trả về 200, trường `id` chỉ xuất hiện 1 lần | `200 OK`, mỗi phần tử chỉ chứa một khóa `"id"` và một khóa `"title"` | Hàm `ParseAssignmentFields` sử dụng `.Distinct()` để loại bỏ các trường trùng lặp. |
| Gửi `POST /graphql` thiếu header `Content-Type` | Máy chủ từ chối với lỗi 415 | `415 Unsupported Media Type` | ASP.NET Core Minimal API yêu cầu `Content-Type: application/json` để ánh xạ body vào `GraphqlRequest`. |
| Gọi `GET /graphql?query={assignments{id}}` | Báo lỗi 405 sai phương thức HTTP | `405 Method Not Allowed` | Máy chủ chỉ đăng ký điểm cuối bằng `app.MapPost("/graphql", ...)`. |

---

## 5. Kết quả bài tập mở rộng (BT1 – BT4)

- **BT1 (Đã cài đặt trong mã nguồn):** Đã bổ sung `MaxPoints` vào record `Assignment`, danh sách `SupportedAssignmentFields`, nhánh resolver `"maxPoints"`, truy vấn bảng điều khiển giảng viên trong `Submission.GraphqlClient` và Ca 3 trong `requests.http`.
- **BT2 (Hướng thiết kế truy vấn lồng):** Thay Regex một cấp bằng bộ phân tích đệ quy `ParseSelectionSet` tạo cây trường (`Field` gồm `Name` và danh sách con `Selections`); tại resolver, khi gặp `"submissions"`, duyệt danh sách `assignment.Submissions` và gọi đệ quy hàm `Shape`.
- **BT3 (Đo dung lượng REST vs GraphQL):** Trên màn hình danh sách chỉ cần `id`, `title`, `isOpen`, REST (`GET /api/assignments`) trả về toàn bộ 7 trường kèm mảng `submissions`, trong khi GraphQL (`POST /graphql`) chỉ trả đúng 3 trường cần thiết, giúp giảm mạnh dung lượng truyền tải trên mạng.
- **BT4 (Lược đồ SDL bảng điều khiển giảng viên):**
  ```graphql
  type Student {
    code: String!
    fullName: String!
  }

  type AssignmentDashboard {
    id: ID!
    title: String!
    dueDate: String!
    submissionCount: Int!
    gradedRate: Float!
    lateStudents: [Student!]!
  }

  type Query {
    dashboard(courseId: ID!): [AssignmentDashboard!]!
  }
  ```

---

## 6. Ảnh chụp kết quả chạy thực tế

*(Chụp màn hình 2 cửa sổ Terminal chạy `Submission.GraphqlApi` và `Submission.GraphqlClient`, cùng kết quả chạy `requests.http`, sau đó chèn vào đây trước khi tạo Pull Request)*
