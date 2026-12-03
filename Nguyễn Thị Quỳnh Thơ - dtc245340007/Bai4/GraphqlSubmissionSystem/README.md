# GraphqlSubmissionSystem (EduSubmit GraphQL · Phần 3 · Bài 4)

Điểm cuối `POST /graphql` cho hệ thống quản lý bài tập EduSubmit, phục vụ nhiều màn hình với hình dạng dữ liệu khác nhau trên cùng một URL, kèm điểm cuối `GET /api/assignments` kiểu REST để đối chiếu kích thước phản hồi và hiệu năng.

## Cấu trúc thư mục

- `GraphqlSubmissionSystem.slnx`: Solution gồm 2 project
- `src/Submission.GraphqlApi/Program.cs`: Máy chủ ASP.NET Core Minimal API (cổng `5000`), dữ liệu mẫu 3 bài tập (có `MaxPoints` theo BT1), `GET /`, `GET /api/assignments`, `POST /graphql`
- `src/Submission.GraphqlApi/SimpleGraphqlExecutor.cs`: Bộ thực thi GraphQL 4 nấc và bộ phân giải `ShapeAssignment` (có trường tính ra `submissionCount` và `maxPoints`)
- `src/Submission.GraphqlClient/Program.cs`: Máy khách gửi truy vấn 2 màn hình, truy vấn BT1 (`maxPoints`), truy vấn lỗi (`score`), đo byte REST vs GraphQL và chạy benchmark 10 lần (BT3)
- `requests.http`: 11 ca kiểm thử HTTP cho REST Client

## Cách chạy

Terminal 1 (máy chủ):
```powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2 (máy khách):
```powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

---

## 1. Thiết kế (5 câu hỏi thiết kế GraphQL)

1. **Màn hình cần trường nào?**
   - Danh sách bài tập trên điện thoại (sinh viên): `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount` (và có thể chọn thêm `maxPoints`).
2. **Kiểu và quan hệ là gì?**
   - Kiểu `Assignment`: `{ id: ID!, title: String!, description: String, dueDate: String, isOpen: Boolean!, maxPoints: Int!, submissionCount: Int! }`.
   - Quan hệ miền dữ liệu: mỗi `Assignment` chứa danh sách nhiều `Submission` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   - Điểm vào đọc dữ liệu là `Query.assignments`, truy cập qua một điểm cuối HTTP duy nhất: `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc thẳng từ thuộc tính của `Assignment` trong bộ nhớ.
   - `dueDate`: chuyển `DateOnly` sang chuỗi định dạng `"yyyy-MM-dd"`.
   - `submissionCount`: trường tính ra từ `assignment.Submissions.Count` (máy khách không cần tải toàn bộ danh sách `Submissions` để tự đếm).
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, không đúng dạng `assignments { ... }`, hoặc hỏi trường ngoài `SupportedAssignmentFields` (kể cả sai hoa thường) → trả `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Hợp lệ → trả `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.
   - Bản học tập chỉ nhận truy vấn phẳng `assignments { ... }`, chưa hỗ trợ truy vấn lồng, argument hay alias.

---

## 2. Giải thích kỹ thuật

### Vì sao phía máy chủ dùng `Dictionary<string, object?>` trong `ShapeAssignment`?
- Trong GraphQL, **hình dạng JSON trả về phụ thuộc vào truy vấn** mà máy khách gửi lên ở thời điểm chạy (runtime).
- Nếu trả về một `record` hoặc DTO C# cố định (như `Assignment`), `System.Text.Json` sẽ tuần tự hóa toàn bộ các thuộc tính của kiểu đó (hoặc giữ khóa mang giá trị `null`), gây truy xuất thừa (over-fetching).
- Khi dùng `Dictionary<string, object?>`, `ShapeAssignment` chỉ thêm vào từ điển **đúng các khóa có trong `requestedFields`**. Nhờ vậy JSON trả về chỉ chứa đúng trường được hỏi, không có khóa thừa.

### Vì sao phía máy khách dùng `JsonElement?` trong `GraphqlResponse`?
- Mỗi màn hình gửi một truy vấn khác nhau nên nhận về tập trường khác nhau từ cùng `POST /graphql` (lúc thì 3 trường `id, title, isOpen`, lúc thì 4 trường `id, title, dueDate, submissionCount`, lúc khác có `maxPoints`).
- Dùng `JsonElement?` giúp máy khách đọc dữ liệu JSON động theo đúng những trường đã hỏi mà không phải khai báo nhiều lớp DTO cố định cho từng màn hình.

### Chọn REST hay GraphQL cho EduSubmit?
- **Không bỏ REST, kết hợp cả hai theo nhu cầu màn hình**:
  - **Giữ REST** cho các thao tác cốt lõi như tạo bài tập, nộp bài (`POST /api/assignments/{id}/submissions`), hoặc đọc trạng thái một lượt nộp cụ thể vì hợp đồng đơn giản, rõ tài nguyên và tận dụng tốt bộ nhớ đệm HTTP (ETag, Cache-Control) cũng như upload tệp.
  - **Dùng GraphQL** cho các màn hình tổng hợp nhiều tổ hợp dữ liệu hoặc thiết bị di động băng thông hạn chế (ví dụ: danh sách gọn cho sinh viên chỉ lấy `id, title, isOpen` và bảng điều khiển giảng viên lấy thêm `dueDate, submissionCount`) để tránh over-fetching, under-fetching và phình điểm cuối.

---

## 3. Kết quả chạy & So sánh REST vs GraphQL

### Minh chứng chạy `Submission.GraphqlClient` (2 màn hình, BT1 `maxPoints`, lỗi `400`, đo byte & BT3)

![Kết quả chạy Submission.GraphqlClient](./images/edusubmit-client-run.png)

### So sánh kích thước màn hình danh sách (1 lần gọi)

![Biểu đồ so sánh kích thước REST vs GraphQL](./images/edusubmit-byte-chart.png)

- `REST GET /api/assignments` (trả đủ mọi trường gồm `description`, `dueDate`, `maxPoints`, `submissions`): **`656 byte`**
- `GraphQL POST /graphql` (chỉ chọn `id, title, isOpen`): **`189 byte`**
- **Tiết kiệm**: **`71.2%`** băng thông ngay cả khi mới chỉ có 3 bài tập mẫu.

### Bài tập 3 · Đo hiệu năng 10 lần gọi (`id, title`)
| Phương thức | Tổng byte (10 lần) | Thời gian đo trên localhost |
|---|---:|---:|
| REST `GET /api/assignments` | 6 560 byte | 3,76 ms |
| GraphQL `POST /graphql` | 1 460 byte | 7,85 ms |

- **Nhận xét**: Tổng dung lượng GraphQL nhỏ hơn **~4,5 lần** vì loại bỏ `description`, `dueDate`, `isOpen`, `maxPoints` và mảng `submissions`. Thời gian trên cùng máy (`localhost`) gần tương đương (GraphQL nhỉnh hơn một chút do phải chạy Regex phân tích truy vấn), nhưng trên mạng thật/di động chậm thì dung lượng nhỏ hơn sẽ giúp giảm đáng kể thời gian truyền tải.

### Bài tập 4 · Tham khảo lược đồ SDL cho bảng điều khiển giảng viên
```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  submissionCount: Int!
  gradedRate: Float!        # ti le da cham (0..1)
  lateStudents: [Student!]! # danh sach sinh vien tre han
}

type Student {
  code: String!
  fullName: String!
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```

---

## 4. Bảng phá thử EduSubmit GraphQL

![Kết quả chạy HTTP và các ca phá thử EduSubmit GraphQL](./images/edusubmit-api-http-tests.png)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | 400 báo trường `Title` không hợp lệ | `400` `"Truong khong ho tro: Title. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount."` | Kiểm tra tập trường bằng `StringComparer.Ordinal` nên phân biệt chữ hoa/thường. |
| `{ assignments { title submissions { status } } }` | 400 vì chưa hỗ trợ lồng `{ }` | `400` `"Truy van can co dang: query { assignments { id title } }."` | Regex `[A-Za-z\s]+?` chỉ khớp tên trường phẳng bên trong `assignments { ... }`, chưa hỗ trợ selection set lồng nhau (BT2). |
| `{ assignment(id: 1) { title } }` | 400 vì không khớp `assignments` và có argument | `400` `"Truy van can co dang: query { assignments { id title } }."` | Bản tối giản chỉ có điểm vào `assignments` không tham số. |
| `{ assignments { id id title } }` | 200 nhưng `id` chỉ xuất hiện 1 lần | `200` `{"data":{"assignments":[{"id":1,"title":"Bai tap REST API"},...]}}` | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` loại bỏ trường lặp. |
| `POST /graphql` thân `{"query": ""}` | 400 báo truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Chặn ở nấc 1 (`string.IsNullOrWhiteSpace(query)`) trước khi phân tích cú pháp. |
| `POST /graphql` thiếu `Content-Type: application/json` (`text/plain`) | 415 Unsupported Media Type | `415 Unsupported Media Type` | ASP.NET Core Minimal API yêu cầu `Content-Type: application/json` để bind `GraphqlRequest`. |
| `GET /graphql?query={assignments{id}}` | 405 Method Not Allowed | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost("/graphql", ...)`. |
| `POST /graphql` thân `{"q": "{ assignments { id } }"}` | 400 báo truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Tên khóa JSON sai (`q` thay vì `query`) khiến `request.Query` là `null`, rơi vào nấc 1. |
| Tắt máy chủ rồi chạy `Submission.GraphqlClient` | Máy khách báo lỗi kết nối nhưng không văng crash | In `"Loi ket noi: No connection could be made because the target machine actively refused it. (localhost:5000)"` và kết thúc an toàn | `SendGraphqlQueryAsync`, `ComparePayloadBytesAsync` và `RunBenchmark10CallsAsync` đều bắt `HttpRequestException`. |
