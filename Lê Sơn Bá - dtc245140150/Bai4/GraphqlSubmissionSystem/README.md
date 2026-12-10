# Bài 4: EduSubmit GraphQL (`GraphqlSubmissionSystem`)

- **Sinh viên:** Lê Sơn Bá
- **MSSV:** DTC245140150
- **Môn học:** Phát triển ứng dụng phân tán – Bài 4 (REST và GraphQL)

---

## 1. Cấu trúc thư mục

```text
GraphqlSubmissionSystem/
├─ GraphqlSubmissionSystem.slnx
├─ requests.http
├─ README.md
└─ src/
   ├─ Submission.GraphqlApi/
   │  ├─ Program.cs
   │  ├─ SimpleGraphqlExecutor.cs
   │  └─ Properties/launchSettings.json
   └─ Submission.GraphqlClient/
      └─ Program.cs
```

---

## 2. Thiết kế (5 câu hỏi thiết kế GraphQL)

1. **Màn hình cần trường nào?**
   - Danh sách gọn cho sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `maxPoints`, `submissionCount`.
   - Kiểm tra BT1: `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`; mỗi `Assignment` có danh sách `List<Submission>` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   - `Query.assignments` qua một điểm cuối duy nhất `POST /graphql` (ngoài ra giữ `GET /api/assignments` kiểu REST để so sánh kích thước phản hồi).
4. **Resolver lấy dữ liệu từ đâu?**
   - Dữ liệu mẫu trong bộ nhớ (`List<Assignment>`):
     - Các trường đọc thẳng từ thuộc tính: `id`, `title`, `description`, `isOpen`, `maxPoints`.
     - Trường định dạng: `dueDate` → chuỗi `yyyy-MM-dd`.
     - Trường tính ra: `submissionCount` → `assignment.Submissions.Count`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai cú pháp `assignments { ... }`, hoặc chứa trường không nằm trong `SupportedAssignmentFields` (phân biệt hoa thường `Ordinal`) → trả `HTTP 400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Bản tối giản dùng Regex để minh họa cơ chế phân tích – kiểm tra – phân giải, chưa hỗ trợ truy vấn lồng, argument hay alias.

---

## 3. Giải thích kỹ thuật

- **Vì sao phía máy chủ dùng `Dictionary<string, object?>`?**
  - GraphQL yêu cầu JSON trả về chỉ chứa đúng những trường mà máy khách yêu cầu. Dùng `Dictionary<string, object?>` trong `ShapeAssignment` giúp chỉ thêm đúng khóa được hỏi; các trường không hỏi sẽ **không có khóa trong JSON** (thay vì có khóa mang giá trị `null` như khi trả về một DTO/record cố định).
- **Vì sao phía máy khách dùng `JsonElement`?**
  - Cùng một URL `POST /graphql`, mỗi màn hình gửi một truy vấn khác nhau và nhận về một hình dạng JSON khác nhau (ví dụ màn hình SV chỉ có 3 khóa, bảng điều khiển GV có 5 khóa). Dùng `JsonElement? Data` giúp máy khách đọc linh hoạt mọi hình dạng dữ liệu mà không phải định nghĩa nhiều lớp DTO cứng cho từng màn hình.
- **Chọn REST hay GraphQL cho EduSubmit?**
  - **Kết hợp cả hai:**
    - Giữ **REST** cho các thao tác cốt lõi có hợp đồng cố định, cần mã trạng thái/đệm HTTP hoặc gửi tệp (tạo bài tập, nộp bài `POST`, đọc trạng thái một lượt nộp).
    - Dùng **GraphQL** cho các màn hình đọc tổng hợp như danh sách bài tập trên di động hoặc bảng điều khiển giảng viên, giúp tránh *over-fetching* (giảm dung lượng truyền tải), tránh *under-fetching* (giảm số lượt đi–về), và không làm phình thêm điểm cuối mỗi khi giao diện đổi nhu cầu.

---

## 4. Kết quả chạy thực tế & So sánh hiệu năng (BT1 + BT3)

Lệnh chạy:
- Terminal 1: `dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000`
- Terminal 2: `dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000`

Kết quả thu được từ máy khách:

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
      "maxPoints": 10,
      "submissionCount": 2
    },
    {
      "id": 2,
      "title": "Bai tap SignalR",
      "dueDate": "2026-03-22",
      "maxPoints": 10,
      "submissionCount": 1
    },
    {
      "id": 3,
      "title": "Bai tap GraphQL",
      "dueDate": "2026-03-29",
      "maxPoints": 15,
      "submissionCount": 0
    }
  ]
}

BT1 - Truy van truong maxPoints
-------------------------------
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
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount.

So sanh kich thuoc phan hoi cho man hinh danh sach
--------------------------------------------------
REST    GET  /api/assignments : 635 byte (du moi truong)
GraphQL POST /graphql         : 189 byte (id, title, isOpen)
Giam                          : 70.2%

BT3 - Do hieu nang 10 lan goi (id, title)
-----------------------------------------
REST    GET  /api/assignments x10 : 6350 byte, 4.20 ms
GraphQL POST /graphql         x10 : 1460 byte, 9.25 ms
```

**Nhận xét BT3:**
- Tổng kích thước truyền tải qua mạng của GraphQL (`1460 byte`) nhỏ hơn REST (`6350 byte`) khoảng **4.35 lần** vì loại bỏ `description`, `dueDate`, `isOpen`, `maxPoints` và mảng `submissions`.
- Trên cùng một máy (`localhost`), thời gian xử lý của GraphQL (`9.25 ms`) cao hơn chút ít so với REST (`4.20 ms`) do máy chủ cần bước phân tích Regex và tạo `Dictionary`, nhưng khi chạy qua mạng di động có độ trễ/băng thông thấp, việc giảm > 70% dung lượng sẽ giúp tải trang nhanh hơn rõ rệt.

---

## 5. Bảng phá thử (Thực nghiệm 7 ca)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | 400 báo trường không hỗ trợ | `400` `"Truong khong ho tro: Title..."` | `SupportedAssignmentFields` so khớp bằng `StringComparer.Ordinal` nên phân biệt chữ hoa/thường. |
| `{ assignments { title submissions { status } } }` | 400 báo sai dạng truy vấn | `400` `"Truy van can co dang: query { assignments { id title } }."` | Bản học tập dùng Regex đơn cấp nên chưa phân tích được cặp `{ }` lồng nhau. |
| `{ assignment(id: 1) { title } }` | 400 báo sai dạng truy vấn | `400` `"Truy van can co dang: query { assignments { id title } }."` | Chưa hỗ trợ trường `assignment` đơn lẻ và argument `(id: 1)`. |
| `POST /graphql` với thân `{"query": ""}` | 400 báo truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Bị chặn ngay ở nấc kiểm tra 1 (`string.IsNullOrWhiteSpace`). |
| `POST /graphql` thiếu header `Content-Type` | 415 Unsupported Media Type | `415` (thân rỗng) | ASP.NET Core model binding yêu cầu `Content-Type: application/json`. |
| `GET /graphql?query={assignments{id}}` | 405 Method Not Allowed | `405` (thân rỗng) | Chỉ ánh xạ `app.MapPost("/graphql", ...)`, không mở phương thức `GET`. |
| `POST /graphql` với thân `{"q": "..."}` | 400 báo truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Sai tên khóa JSON nên `request.Query` nhận giá trị `null`. |
| Tắt API rồi chạy `Submission.GraphqlClient` | Bắt ngoại lệ mạng, không sập | In `Loi ket noi: No connection could be made...` | Máy khách bọc `HttpRequestException` nên dừng an toàn, không crash. |

---

## 6. BT4 – Lược đồ SDL cho bảng điều khiển giảng viên

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  maxPoints: Int!
  submissionCount: Int!
  gradedRate: Float!
  lateStudents: [Student!]!
}

type Student {
  code: String!
  fullName: String!
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```
