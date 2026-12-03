# EduSubmit GraphQL (`GraphqlSubmissionSystem`) — Phần 3 (Slides 50–64)

Áp dụng GraphQL vào bài toán **EduSubmit**: cùng một điểm cuối `POST /graphql` phục vụ đồng thời nhiều màn hình (danh sách gọn cho sinh viên, bảng điều khiển giảng viên, kiểm tra BT1 `maxPoints`), đồng thời cung cấp `GET /api/assignments` để so sánh kích thước phản hồi với REST.

## Cấu trúc thư mục

```text
GraphqlSubmissionSystem/
├─ GraphqlSubmissionSystem.slnx
├─ requests.http
├─ README.md
└─ src/
   ├─ Submission.GraphqlApi/      (máy chủ, cổng 5000: Program.cs, SimpleGraphqlExecutor.cs)
   └─ Submission.GraphqlClient/   (máy khách console: Program.cs)
```

## Thiết kế (5 câu hỏi thiết kế GraphQL cho EduSubmit)

1. **Màn hình cần trường nào?**
   - Màn hình danh sách sinh viên: `id`, `title`, `isOpen`.
   - Màn hình bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
   - Mở rộng BT1: `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`; một `Assignment` có danh sách `Submission` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   - `Query.assignments` qua điểm cuối duy nhất `POST /graphql` (cùng `GET /` giới thiệu dịch vụ và `GET /api/assignments` để so sánh REST).
4. **Resolver lấy dữ liệu từ đâu?**
   - Các trường `id`, `title`, `description`, `isOpen`, `maxPoints` đọc trực tiếp từ `record Assignment` trong bộ nhớ.
   - `dueDate` định dạng `DateOnly` sang chuỗi `yyyy-MM-dd`.
   - `submissionCount` là trường tính ra bằng `assignment.Submissions.Count`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai cú pháp `assignments { ... }`, hoặc chứa trường ngoài danh sách hỗ trợ → `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Truy vấn hợp lệ → `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.
   - Bản `SimpleGraphqlExecutor` dùng Regex nên chưa hỗ trợ truy vấn lồng và argument (được mở rộng ở bài tập cuối chương trong thư mục `LoiGiai/`).

## Giải thích

- **Vì sao máy chủ dùng `Dictionary<string, object?>` trong `ShapeAssignment`?**
  Mỗi truy vấn của máy khách chỉ hỏi một tập con các trường của `Assignment`. Nếu trả về `record Assignment`, `System.Text.Json` sẽ tuần tự hóa đủ mọi thuộc tính. Dùng `Dictionary<string, object?>` giúp chỉ thêm đúng các khóa được hỏi; trường không hỏi không nằm trong từ điển nên không xuất hiện trong JSON (không bị gửi thừa và không bị biến thành `null`).
- **Vì sao máy khách dùng `JsonElement? Data`?**
  Cùng gọi `POST /graphql`, mỗi màn hình nhận một hình dạng JSON khác nhau (`id, title, isOpen` hoặc `id, title, dueDate, submissionCount`). Dùng `JsonElement?` cho phép máy khách đọc dữ liệu động theo cấu trúc phản hồi mà không cần tạo nhiều class DTO cố định cho từng màn hình.
- **Chọn REST hay GraphQL cho EduSubmit?**
  EduSubmit dùng **cả hai**: giữ **REST** cho các thao tác cốt lõi cố định (tạo bài tập, nộp bài/upload tệp, đọc trạng thái một lượt nộp) vì hợp đồng đơn giản và tận dụng được bộ nhớ đệm HTTP; dùng **GraphQL** cho các màn hình tổng hợp (bảng điều khiển giảng viên, ứng dụng di động nhiều màn hình) để máy khách tự chọn đúng trường cần thiết, tránh over-fetching và giảm số lượt đi–về.

## Cách chạy

Terminal 1 (máy chủ, cổng 5000):

```powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2 (máy khách):

```powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

## Kết quả chạy thật

```text
Truy van gon cho danh sach bai tap
----------------------------------
{
  "assignments": [
    {
      "id": 1,
      "title": "Bai tap REST API",
      "isOpen": true
    },
    {
      "id": 2,
      "title": "Bai tap SignalR",
      "isOpen": true
    },
    {
      "id": 3,
      "title": "Bai tap GraphQL",
      "isOpen": false
    }
  ]
}

Truy van cho bang dieu khien giang vien
---------------------------------------
{
  "assignments": [
    {
      "id": 1,
      "title": "Bai tap REST API",
      "dueDate": "2026-03-15",
      "submissionCount": 2
    },
    {
      "id": 2,
      "title": "Bai tap SignalR",
      "dueDate": "2026-03-22",
      "submissionCount": 1
    },
    {
      "id": 3,
      "title": "Bai tap GraphQL",
      "dueDate": "2026-03-29",
      "submissionCount": 0
    }
  ]
}

BT1 - Truy van kem truong maxPoints
-----------------------------------
{
  "assignments": [
    {
      "id": 1,
      "title": "Bai tap REST API",
      "maxPoints": 10
    },
    {
      "id": 2,
      "title": "Bai tap SignalR",
      "maxPoints": 10
    },
    {
      "id": 3,
      "title": "Bai tap GraphQL",
      "maxPoints": 15
    }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints

So sanh kich thuoc phan hoi cho man hinh danh sach
--------------------------------------------------
REST    GET /api/assignments : 631 byte (du moi truong)
GraphQL POST /graphql        : 189 byte (id, title, isOpen)
Tiet kiem                    : 70.0%
```

## Phá thử EduSubmit GraphQL

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
| --- | --- | --- | --- |
| `{ assignments { Title } }` | 400 vì sai hoa thường | `400`: `"Truong khong ho tro: Title. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints"` | So khớp tên trường phân biệt hoa thường (`StringComparer.Ordinal`). |
| `{ assignments { title submissions { status } } }` | 400 vì Regex chưa hiểu `{ }` lồng | `400`: `"Truy van can co dang: query { assignments { id title } }."` | Bản `SimpleGraphqlExecutor` dùng Regex phẳng, chưa hỗ trợ truy vấn lồng (giải ở BT2 trong `LoiGiai/`). |
| `{ assignment(id: 1) { title } }` | 400 vì chưa hỗ trợ argument | `400`: `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ khớp `assignments { ... }`, chưa phân tích được tham số `(id: 1)`. |
| `{ assignments { id id title } }` | 200, `id` chỉ xuất hiện một lần | `200`: mỗi bài tập chỉ có `"id"` và `"title"` | `Distinct(StringComparer.Ordinal)` loại bỏ tên trường trùng lặp. |
| `query { banana { id } assignments { id } }` | 200, bỏ qua `banana` và vẫn trả `assignments` | `200`: `{"data":{"assignments":[{"id":1},{"id":2},{"id":3}]},"errors":null}` | Regex chỉ tìm khối `assignments { ... }`; đây là lý do dự án thật cần bộ phân tích cú pháp chuẩn. |
| `POST /graphql` thiếu `Content-Type` | 415 Unsupported Media Type | `415 Unsupported Media Type` | Minimal API model binding yêu cầu header `Content-Type: application/json`. |
| `GET /graphql?query={assignments{id}}` | 405 Method Not Allowed | `405 Method Not Allowed` | Điểm cuối chỉ ánh xạ `MapPost("/graphql", ...)`. |
| Thân `{"q": "{ assignments { id } }"}` | 400 báo truy vấn rỗng | `400`: `"Truy van GraphQL khong duoc rong."` | Thiếu khóa `"query"` nên `request.Query` là `null`, dừng ở nấc kiểm tra đầu tiên. |
| Tắt máy chủ rồi chạy `Submission.GraphqlClient` | Máy khách báo lỗi kết nối nhưng không sập | In thông báo `Khong ket noi duoc toi may chu (...)`, mã thoát `0` | Bắt `HttpRequestException` trong `SendGraphqlQueryAsync` và `CompareResponseSizesAsync`. |

## BT4 — Thiết kế lược đồ SDL cho bảng điều khiển giảng viên

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  submissionCount: Int!
  gradedRate: Float!         # tỉ lệ đã chấm trong khoảng 0..1
  lateStudents: [Student!]!  # danh sách sinh viên nộp trễ hạn
}

type Student {
  code: String!
  fullName: String!
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```

Truy vấn mẫu cho màn hình bảng điều khiển (một lượt đi–về):

```graphql
query {
  dashboard(courseId: "PTUDPT") {
    title
    submissionCount
    gradedRate
    lateStudents {
      code
      fullName
    }
  }
}
```

## Bài tập cuối chương (BT2, BT3, BT4)

Xem lời giải cài đặt đầy đủ (`GraphqlParser` đệ quy cho truy vấn lồng, `EduSchema` hỗ trợ `argument`, `variable`, `alias`, `mutation submitAssignment`, `GET /graphql/schema`, và đo hiệu năng 10 lượt REST vs GraphQL) trong thư mục [LoiGiai](../LoiGiai).
