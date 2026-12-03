# EduSubmit GraphQL — GraphqlSubmissionSystem (Bài 4)

Ứng dụng ASP.NET Core Minimal API cài đặt điểm cuối `POST /graphql` song song với `GET /api/assignments` (REST) cho hệ thống quản lý bài tập và lượt nộp **EduSubmit**, phục vụ nhiều màn hình với một URL duy nhất.

## Cấu trúc thư mục

```text
GraphqlSubmissionSystem/
├─ GraphqlSubmissionSystem.slnx
├─ requests.http
├─ README.md
├─ .gitignore
├─ images/
│  ├─ 03_edusubmit_run.png
│  └─ 04_break_tests.png
└─ src/
   ├─ Submission.GraphqlApi/
   │  ├─ Program.cs
   │  └─ SimpleGraphqlExecutor.cs
   └─ Submission.GraphqlClient/
      └─ Program.cs
```

## Cách chạy

Mở 2 terminal trong thư mục `GraphqlSubmissionSystem/`:

- **Terminal 1 (Máy chủ, cổng 5000):**
  ```powershell
  dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
  ```
- **Terminal 2 (Máy khách console):**
  ```powershell
  dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
  ```

---

## Thiết kế (5 câu hỏi thiết kế GraphQL)

1. **Màn hình cần trường nào?**
   - Danh sách sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
   - Bài tập mở rộng (BT1): `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id, title, description, dueDate, isOpen, submissionCount, maxPoints }`.
   - Một `Assignment` có nhiều `Submission(studentCode, status)`.
3. **Điểm vào ở đâu?**
   - `Query.assignments` qua một điểm cuối duy nhất `POST /graphql` (kèm `GET /api/assignments` để so sánh kích thước phản hồi với REST).
4. **Resolver lấy dữ liệu từ đâu?**
   - 5 trường (`id`, `title`, `description`, `isOpen`, `maxPoints`) đọc trực tiếp từ thuộc tính của `Assignment`.
   - `dueDate` định dạng `DateOnly` thành chuỗi `"yyyy-MM-dd"`.
   - `submissionCount` là trường tính ra (`assignment.Submissions.Count`).
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai cú pháp `assignments { ... }`, hoặc chứa trường không nằm trong `SupportedAssignmentFields` -> trả `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Hợp lệ -> trả `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

---

## Giải thích kỹ thuật

### Vì sao dùng `Dictionary<string, object?>` ở máy chủ và `JsonElement` ở máy khách?
- **Phía máy chủ (`Dictionary<string, object?>`)**: Hình dạng JSON trả về trong GraphQL thay đổi tùy theo truy vấn của máy khách (màn hình sinh viên chỉ lấy 3 trường, bảng điều khiển giảng viên lấy 4 trường). Nếu dùng một `record`/DTO cố định, `System.Text.Json` sẽ tuần tự hóa mọi thuộc tính (gây dư thừa `null` hoặc over-fetching). Dùng `Dictionary<string, object?>` trong `ShapeAssignment` giúp chỉ chèn đúng các khóa được yêu cầu vào JSON.
- **Phía máy khách (`JsonElement? Data`)**: Máy khách không thể ép phản hồi về một DTO cố định vì mỗi truy vấn trả về một tập trường khác nhau. `JsonElement` cho phép đọc cấu trúc JSON động một cách linh hoạt sau khi kiểm tra `IsSuccessStatusCode` và `Errors`.

### REST hay GraphQL cho EduSubmit?
EduSubmit chọn **cả hai** dựa trên nhu cầu thực tế của từng màn hình:
- **REST (`/api/...`)**: Giữ cho các thao tác cốt lõi (tạo bài tập, nộp bài, đọc trạng thái một tài nguyên cụ thể) vì có hợp đồng rõ ràng, tận dụng tốt bộ nhớ đệm HTTP (ETag, Cache-Control) và mã trạng thái chuẩn.
- **GraphQL (`POST /graphql`)**: Dùng cho các màn hình tổng hợp hoặc hiển thị danh sách linh hoạt trên nhiều thiết bị (danh sách gọn cho sinh viên, bảng điều khiển giảng viên cần `submissionCount`, hoặc thêm `maxPoints`) để tránh **over-fetching** (giảm 71,3% dung lượng trong thử nghiệm thực tế), tránh **under-fetching** và **phình điểm cuối**.

---

## Phá thử (Thí nghiệm)

| Thao tác (`requests.http`) | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
| --- | --- | --- | --- |
| `{ assignments { Title } }` | 400 báo lỗi trường không hỗ trợ | `400` — `"Truong khong ho tro: Title. Cac truong ho tro: ..."` | Kiểm tra tên trường phân biệt hoa thường (`StringComparer.Ordinal`). |
| `{ assignments { title submissions { status } } }` | 400 báo sai dạng truy vấn | `400` — `"Truy van can co dang: query { assignments { id title } }."` | Bản học tập dùng Regex đơn cấp, chưa hỗ trợ truy vấn lồng `{ { } }`. |
| `{ assignment(id: 1) { title } }` | 400 báo sai dạng truy vấn | `400` — `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ khớp `assignments { ... }`, chưa hỗ trợ argument. |
| `{ assignments { id id title } }` | 200 OK, `id` chỉ xuất hiện 1 lần | `200` — mỗi phần tử chỉ có `"id"` và `"title"` | `ParseAssignmentFields` dùng `.Distinct(StringComparer.Ordinal)` loại bỏ trường trùng. |
| Thân `{ "query": "" }` | 400 báo truy vấn rỗng | `400` — `"Truy van GraphQL khong duoc rong."` | Nấc kiểm tra 1 trong `Execute`: `string.IsNullOrWhiteSpace(query)`. |
| `POST /graphql` thiếu/sai `Content-Type` (`text/plain`) | 415 Unsupported Media Type | `415` — thân rỗng | Model binding `(GraphqlRequest? request)` yêu cầu `application/json`. |
| `GET /graphql?query={assignments{id}}` | 405 Method Not Allowed | `405` — thân rỗng | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| Thân `{ "q": "..." }` | 400 báo truy vấn rỗng | `400` — `"Truy van GraphQL khong duoc rong."` | Sai tên khóa JSON nên `request.Query` bị `null` -> rơi vào nấc 1. |
| Tắt máy chủ rồi chạy máy khách | Máy khách báo lỗi kết nối, không sập | `Loi ket noi: No connection could be made... (localhost:5000)` | Máy khách bọc `try/catch (HttpRequestException)` nên xử lý êm ái. |

---

## Kết quả chạy thật

![Kết quả chạy EduSubmit GraphQL](images/03_edusubmit_run.png)

![Kết quả chạy các ca phá thử HTTP](images/04_break_tests.png)
