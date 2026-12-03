# Báo cáo Thực hành Bài 4: Các kiểu API phía máy khách – REST và GraphQL

- **Sinh viên:** Hoàng Trang Hiên
- **Mã sinh viên:** dtc245200494
- **Lớp:** CNTTK23C
- **Học phần:** Phát triển ứng dụng phân tán
- **Giảng viên:** TS. Dương Thu Mây

---

## Cấu trúc thư mục Bài 4

```text
Bai4/
├── README.md                          # Báo cáo tổng hợp, thiết kế, giải thích & bảng phá thử
├── img/                               # Ảnh minh chứng kết quả chạy thật
├── BookGraphql/                       # Phần 2: Luyện tập GraphQL cơ bản (cổng 5200)
│   ├── BookGraphql.slnx
│   ├── Directory.Build.props
│   ├── requests.http                  # 9 ca kiểm thử HTTP
│   └── src/
│       ├── BookGraphql.Api/           # Minimal API + ExecuteQuery + ShapeBook
│       └── BookGraphql.Client/        # HttpClient + JsonElement (3 truy vấn)
└── GraphqlSubmissionSystem/           # Phần 3: Áp dụng vào EduSubmit (cổng 5000)
    ├── GraphqlSubmissionSystem.slnx
    ├── Directory.Build.props
    ├── README.md
    ├── requests.http                  # 11 ca kiểm thử HTTP (GET/POST/lỗi/phá thử)
    └── src/
        ├── Submission.GraphqlApi/     # Program.cs + SimpleGraphqlExecutor.cs (có BT1 maxPoints)
        └── Submission.GraphqlClient/  # 2 màn hình + lỗi + đo byte REST/GraphQL + BT3 10 lần
```

---

## I. Phần 2 – Thực hành `BookGraphql` (Cổng 5200)

### 1. Lược đồ SDL và ánh xạ `record Book`
```graphql
type Book {
  id: ID!
  title: String!
  author: String!
  year: Int
  genre: String
}

type Query {
  books: [Book!]!
}
```
Ánh xạ sang C# trong [BookGraphql.Api/Program.cs](BookGraphql/src/BookGraphql.Api/Program.cs):
- `record Book(int Id, string Title, string Author, int Year, string Genre);` kèm dữ liệu mẫu 5 cuốn sách trong bộ nhớ.
- Một điểm cuối duy nhất `app.MapPost("/graphql", ...)` nhận `{ "query": "..." }`, thực hiện 4 bước: kiểm tra rỗng → `ParseBookFields` (Regex) → đối chiếu danh sách trường hợp lệ → `ShapeBook` trả `Dictionary<string, object?>`.
- Ở `GraphqlResponse`, thuộc tính `HasErrors` gắn `[JsonIgnore]` để JSON phản hồi chỉ gồm `data` và `errors` đúng chuẩn GraphQL.

### 2. Kết quả chạy thật 2 tiến trình (`BookGraphql.Api` + `BookGraphql.Client`)
![Kết quả chạy BookGraphql.Client](img/1-bookgraphql-client-ket-qua.png)

- **Truy vấn rút gọn (`id`, `title`):** mỗi cuốn sách chỉ có đúng 2 khóa.
- **Truy vấn đầy đủ (`id`, `title`, `author`, `year`, `genre`):** trả đủ 5 khóa.
- **Truy vấn lỗi (`id`, `price`):** máy chủ trả `400 Bad Request` và máy khách in thông báo `Loi 400: Truong khong ho tro: price...` mà không sập.

### 3. Kiểm thử HTTP & Phá thử `BookGraphql`
![Kiểm thử curl BookGraphql](img/2-bookgraphql-pha-thu-curl.png)

| STT | Thao tác (`BookGraphql/requests.http`) | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|:---:|:---|:---|:---|:---|
| 1 | `GET http://localhost:5200/` | `200 OK` kèm tên dịch vụ | `200 OK` `{"service":"BookGraphqlApi","graphqlEndpoint":"/graphql"}` | Kiểm tra dịch vụ đang hoạt động |
| 2 | `{ books { Title } }` | Lỗi `400` vì viết hoa `Title` | `400` `"Truong khong ho tro: Title..."` | Kiểm tra trường dùng `StringComparer.Ordinal` phân biệt hoa thường |
| 3 | `{ book(id: 3) { title } }` | Lỗi `400` vì không khớp `books { ... }` | `400` `"Truy van can co dang: query { books { id title } }."` | Bản học tập tối giản chưa hỗ trợ trường `book` và argument |
| 4 | Thân `{"query": ""}` | Lỗi `400` truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `ExecuteQuery` chặn chuỗi rỗng |
| 5 | `GET http://localhost:5200/graphql` | `405 Method Not Allowed` | `405 Method Not Allowed` (`Allow: POST`) | Chỉ ánh xạ `MapPost("/graphql")` |
| 6 | `POST /graphql` bỏ header `Content-Type` | `415 Unsupported Media Type` | `415 Unsupported Media Type` | Model binding record JSON yêu cầu `application/json` |

---

## II. Phần 3 – EduSubmit GraphQL: `GraphqlSubmissionSystem` (Cổng 5000)

### 1. Thiết kế (5 câu hỏi thiết kế – Slide 52)

1. **Màn hình cần trường nào?**
   - **Màn hình danh sách cho sinh viên:** chỉ cần 3 trường `id`, `title`, `isOpen`.
   - **Bảng điều khiển giảng viên:** cần `id`, `title`, `dueDate`, `submissionCount` (và mở rộng **BT1** thêm `maxPoints`).
2. **Kiểu và quan hệ là gì?**
   - Kiểu `Assignment` gồm: `id`, `title`, `description`, `dueDate`, `isOpen`, `maxPoints` (BT1), `submissionCount`.
   - Quan hệ: một `Assignment` có nhiều `Submission` (`studentCode`, `status`).
   ```graphql
   type Assignment {
     id: ID!
     title: String!
     description: String
     dueDate: String
     isOpen: Boolean!
     maxPoints: Int!
     submissionCount: Int!
   }

   type Query {
     assignments: [Assignment!]!
   }
   ```
3. **Điểm vào ở đâu?**
   - Điểm vào đọc dữ liệu là `Query.assignments` qua một điểm cuối duy nhất `POST /graphql`.
   - Ngoài ra giữ thêm endpoint REST `GET /api/assignments` để so sánh hiện tượng over-fetching và đo dung lượng byte.
4. **Resolver lấy dữ liệu từ đâu?**
   - Các trường đọc thẳng từ thuộc tính record `Assignment`: `id`, `title`, `description`, `isOpen`, `maxPoints` (BT1).
   - Trường định dạng: `dueDate` chuyển `DateOnly` thành chuỗi `yyyy-MM-dd`.
   - Trường tính ra: `submissionCount` đếm `assignment.Submissions.Count` ngay ở máy chủ, máy khách không cần tải cả mảng `Submissions` về tự đếm.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc hỏi trường không nằm trong `SupportedAssignmentFields` → dừng trước khi lấy dữ liệu, trả `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Truy vấn hợp lệ → trả `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.
   - Giới hạn của bản học tập: dùng Regex nên chưa hỗ trợ truy vấn lồng nhiều cấp, argument, alias hay mutation (những phần này trong dự án thực tế sẽ dùng parser chuẩn như Hot Chocolate).

---

### 2. Giải thích kỹ thuật (Tiêu chí mục 3 – Slide 64)

- **Vì sao phía máy chủ dùng `Dictionary<string, object?>` trong `ShapeAssignment`?**
  - Nếu trả về một `record` hoặc DTO cố định, `System.Text.Json` sẽ tuần tự hóa **toàn bộ mọi thuộc tính** của đối tượng (hoặc vẫn xuất hiện khóa mang giá trị `null` gây lãng phí).
  - Dùng `Dictionary<string, object?>` và chỉ gán đúng những khóa có trong `requestedFields` giúp JSON trả về **chỉ chứa chính xác các trường máy khách đã hỏi**, giải quyết triệt để vấn đề over-fetching.

- **Vì sao phía máy khách dùng `JsonElement?` trong `GraphqlResponse`?**
  - Cùng một điểm cuối `POST /graphql`, mỗi màn hình lại yêu cầu tập trường hoàn toàn khác nhau (SV chỉ lấy 3 trường, GV lấy 4 trường, BT1 lấy `maxPoints`).
  - Nếu ép cứng một class/record DTO phía client thì mỗi màn hình lại phải tạo một DTO mới. `JsonElement?` cho phép đọc linh hoạt cấu trúc JSON bất kỳ theo đúng hình dạng truy vấn gửi đi, kiểm tra `IsSuccessStatusCode` và `Errors` trước khi đọc `Data`.

- **Chọn REST hay GraphQL cho EduSubmit?**
  - **Không bỏ REST, kết hợp cả hai theo nhu cầu màn hình:**
    - **Dùng REST** cho các thao tác cốt lõi có hợp đồng cố định, thay đổi trạng thái hoặc cần tận dụng cache HTTP (CDN/ETag): tạo bài tập (`POST /api/assignments`), nộp bài (`POST /api/assignments/{id}/submissions`), đọc trạng thái một lượt nộp (`GET /api/submissions/{id}`).
    - **Dùng GraphQL** cho các màn hình tổng hợp nhiều biến thể dữ liệu và chạy trên mạng di động băng thông hạn chế: danh sách bài tập rút gọn cho sinh viên và bảng điều khiển tổng hợp số liệu cho giảng viên.

---

### 3. Kết quả chạy thật, BT1 (`maxPoints`), đo byte REST vs GraphQL & BT3

![Kết quả chạy Submission.GraphqlClient và đo byte](img/3-edusubmit-client-va-do-byte.png)

![Biểu đồ so sánh dung lượng phản hồi REST vs GraphQL](img/5-edusubmit-bieu-do-so-sanh-byte.png)

#### Tổng hợp số liệu đo thực tế từ `Submission.GraphqlClient`

| Phép đo | REST (`GET /api/assignments`) | GraphQL (`POST /graphql`) | Nhận xét |
|:---|:---:|:---:|:---|
| **1 lần gọi – Màn hình danh sách SV** (`id`, `title`, `isOpen`) | **631 byte** (đủ mọi trường + `submissions`) | **189 byte** | GraphQL **giảm 70.0%** dung lượng (loại bỏ 442 byte thừa) |
| **BT3: 10 lần gọi** (`id`, `title`) | **6 310 byte** / **2.20 ms** | **1 460 byte** / **2.95 ms** | Tổng byte nhỏ hơn **~4.3 lần**. Trên `localhost` thời gian xấp xỉ nhau (GraphQL nhỉnh hơn ~0.75 ms do tách Regex & dựng Dictionary), nhưng trên mạng di động chậm, lượng byte nhỏ hơn giúp giảm thời gian truyền đáng kể. |

---

### 4. Kiểm thử `requests.http` (11 ca) & Bảng phá thử (8 ca)

![Kết quả kiểm thử HTTP và phá thử EduSubmit GraphQL](img/4-edusubmit-http-va-pha-thu.png)

File [GraphqlSubmissionSystem/requests.http](GraphqlSubmissionSystem/requests.http) chứa **11 ca kiểm thử** (`GET /`, `GET /api/assignments`, 3 truy vấn GraphQL hợp lệ gồm SV / GV / BT1 `maxPoints`, và 6 ca phá thử lỗi).

#### Bảng phá thử EduSubmit GraphQL (Slide 60 & 64)

| STT | Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|:---:|:---|:---|:---|:---|
| 1 | `{ assignments { id score } }` | Trả `400` báo `score` không hỗ trợ | `400 Bad Request` `"Truong khong ho tro: score..."` | Kiểm tra tập trường với `SupportedAssignmentFields` chặn trước khi đọc dữ liệu |
| 2 | `{ assignments { Title } }` | Trả `400` vì sai chữ hoa `T` | `400 Bad Request` `"Truong khong ho tro: Title..."` | So sánh tên trường theo `StringComparer.Ordinal` (phân biệt hoa thường) |
| 3 | `{ assignments { title submissions { status } } }` | Trả `400` vì bản Regex chưa hỗ trợ lồng | `400 Bad Request` `"Truy van can co dang: query { assignments { id title } }."` | Regex `[A-Za-z\s]+?` không cho phép cặp ngoặc `{ }` lồng bên trong |
| 4 | Thân `{"query": ""}` | Trả `400` truy vấn rỗng | `400 Bad Request` `"Truy van GraphQL khong duoc rong."` | `string.IsNullOrWhiteSpace(query)` ở nấc kiểm tra đầu tiên của `Execute` |
| 5 | `{ assignments { id id title } }` | Trả `200`, `id` chỉ xuất hiện 1 lần | `200 OK` mỗi phần tử chỉ có `"id"` và `"title"` | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` loại bỏ trùng lặp |
| 6 | `POST /graphql` thiếu header `Content-Type` | Trả `415 Unsupported Media Type` | `415 Unsupported Media Type` | Minimal API yêu cầu `Content-Type: application/json` để bind `GraphqlRequest` |
| 7 | `GET /graphql?query={assignments{id}}` | Trả `405 Method Not Allowed` | `405 Method Not Allowed` (`Allow: POST`) | Máy chủ chỉ đăng ký `app.MapPost("/graphql", ...)` |
| 8 | Tắt máy chủ rồi chạy `Submission.GraphqlClient` | Client không sập, báo lỗi kết nối | In `Loi ket noi may chu (http://localhost:5000): Connection refused (localhost:5000)` | Hai tiến trình độc lập; `try/catch (HttpRequestException)` giúp máy khách xử lý lỗi mạng an toàn |

---

### 5. BT4 – Thiết kế lược đồ SDL cho Bảng điều khiển Giảng viên (Slide 61 & 63)

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  maxPoints: Int!
  submissionCount: Int!
  gradedRate: Float!         # Tỉ lệ đã chấm (0..1)
  lateStudents: [Student!]!  # Danh sách sinh viên nộp trễ hạn
}

type Student {
  code: String!
  fullName: String!
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}

# Màn hình Bảng điều khiển giảng viên lấy trọn dữ liệu trong 1 truy vấn duy nhất:
query {
  dashboard(courseId: "PTUDPT") {
    title
    maxPoints
    submissionCount
    gradedRate
    lateStudents {
      code
      fullName
    }
  }
}
```
