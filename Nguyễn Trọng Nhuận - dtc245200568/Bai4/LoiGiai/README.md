# LoiGiai — Bài tập cuối chương 4 (BT1–BT4) & tính năng mở rộng

Thư mục này cài đặt đầy đủ lời giải cho các bài tập cuối chương (Slides 61–63) cùng các kỹ thuật GraphQL nâng cao (Slides 42–45):
- **BT1**: Trường `maxPoints` trên `Assignment`.
- **BT2**: Bộ phân tích cú pháp đệ quy `GraphqlParser.cs` (`ParseSelectionSet`, `ParseField`) + kiểm tra lược đồ + phân giải đệ quy trong `EduSchema.cs` hỗ trợ truy vấn lồng `assignments { submissions { studentCode status } }`.
- **BT3**: Đo hiệu năng 10 lần gọi REST (`GET /api/assignments`) và GraphQL (`POST /graphql` chỉ lấy `id, title`).
- **BT4**: Lược đồ SDL cho bảng điều khiển giảng viên (`dashboard(courseId: ID!)`).
- Mở rộng thêm: `argument` (`isOpen`, `status`, `id`), `variable` (`$id`, `$a`, `$c`), `alias` (`dangMo`, `daDong`), `mutation` (`submitAssignment`), và `GET /graphql/schema`.

## Cách chạy

Terminal 1 (máy chủ, cổng 5000):

```powershell
dotnet run --project LoiGiai/Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2 (máy khách):

```powershell
dotnet run --project LoiGiai/Submission.GraphqlClient -- http://localhost:5000
```

Hoặc mở `LoiGiai/requests-loigiai.http` bằng REST Client (gồm 10 ca kiểm thử, trong đó Ca 5 kiểm thử `dangMo` và `daDong` bằng alias).

## Kết quả chạy thật (đo hiệu năng BT3 & các truy vấn)

```text
BT3 - Do hieu nang 10 lan goi (id, title)
-----------------------------------------
REST GET /api/assignments (10 lan): 6750 byte | 4.79 ms
GraphQL POST /graphql     (10 lan): 1460 byte | 4.62 ms
GraphQL nho hon REST      : 4.62x
```

Nhận xét:
- Tổng dung lượng qua mạng của GraphQL giảm **4,62 lần** so với REST (1 460 byte so với 6 750 byte) vì không gửi `description`, `dueDate`, `maxPoints` và mảng `submissions`.
- Trên cùng máy cục bộ (`localhost`), độ trễ mạng gần bằng 0 nên thời gian 2 bên xấp xỉ nhau; trên mạng di động có độ trễ/băng thông hạn chế, việc giảm ~4,6× dung lượng giúp rút ngắn đáng kể thời gian tải.

## BT4 — Lược đồ SDL bảng điều khiển giảng viên

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  submissionCount: Int!
  gradedRate: Float!         # tỉ lệ đã chấm 0..1
  lateStudents: [Student!]!  # sinh viên trễ hạn
}

type Student {
  code: String!
  fullName: String!
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```
