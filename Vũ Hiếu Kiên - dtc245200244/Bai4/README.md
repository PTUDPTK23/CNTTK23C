# Bài 4: Các kiểu API phía máy khách — REST và GraphQL (`BookGraphql` & `EduSubmit GraphQL`)

- **Họ và tên:** Vũ Hiếu Kiên
- **Mã sinh viên:** `dtc245200244`
- **Lớp:** CNTT K23C
- **Học phần:** Phát triển ứng dụng phân tán
- **Môi trường:** Windows 11 | .NET SDK `10.0.201` | ASP.NET Core Minimal API & `HttpClient` (`System.Text.Json`)

---

## 1. Cấu trúc thư mục `Bai4/`

```text
Bai4/
├── README.md                                  # Nhật ký thực hành, thiết kế, giải thích, bảng phá thử & kết quả
├── anh/                                       # 6 ảnh kết quả chạy thực tế
│   ├── buoc1-build.png
│   ├── book-client.png
│   ├── book-phathu.png
│   ├── edusubmit-client.png
│   ├── edusubmit-phathu.png
│   └── edusubmit-loi-ket-noi.png
├── BookGraphql/                               # Phần 2: Thực hành mẫu BookGraphql (cổng 5200)
│   ├── .gitignore
│   ├── BookGraphql.slnx
│   ├── requests.http                          # 9 ca kiểm thử (200, 400, 405, 415)
│   └── src/
│       ├── BookGraphql.Api/Program.cs         # Lược đồ Book + ExecuteQuery (4 nấc) + ShapeBook + POST /graphql
│       └── BookGraphql.Client/Program.cs      # 3 truy vấn (rút gọn, đầy đủ, lỗi price) + xử lý lỗi HTTP/mạng
└── GraphqlSubmissionSystem/                   # Phần 3: EduSubmit GraphQL (cổng 5000)
    ├── .gitignore
    ├── GraphqlSubmissionSystem.slnx
    ├── requests.http                          # 15 ca kiểm thử (REST + GraphQL + BT1 + đủ 8 ca phá thử)
    └── src/
        ├── Submission.GraphqlApi/
        │   ├── Program.cs                     # 3 bài tập mẫu (kèm MaxPoints BT1), GET /api/assignments, POST /graphql
        │   └── SimpleGraphqlExecutor.cs       # Bộ thực thi 3 nấc kiểm tra + ShapeAssignment + submissionCount
        └── Submission.GraphqlClient/
            └── Program.cs                     # 2 màn hình + BT1 maxPoints + lỗi score + đo byte + BT3 (10 lần)
```

---

## 2. Phần 2 — `BookGraphql` (Cổng `5200`)

### 2.1. Lược đồ SDL và ánh xạ sang `record Book`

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

| Trường trong SDL (`camelCase`) | Kiểu C# trong `record Book` (`PascalCase`) | Ghi chú |
| :--- | :--- | :--- |
| `id: ID!` | `int Id` | Khóa định danh cuốn sách |
| `title: String!` | `string Title` | Tên sách |
| `author: String!` | `string Author` | Tác giả |
| `year: Int` | `int Year` | Năm xuất bản |
| `genre: String` | `string Genre` | Thể loại |
| `books: [Book!]!` | `List<Book> books` | Danh sách 5 cuốn sách mẫu trong bộ nhớ |

### 2.2. Lệnh build và chạy 2 tiến trình

```powershell
# Build cả 2 solution của Bài 4 (0 Warning, 0 Error):
dotnet build BookGraphql/BookGraphql.slnx
dotnet build GraphqlSubmissionSystem/GraphqlSubmissionSystem.slnx
```

![Build cả hai solution Bai4](anh/buoc1-build.png)

```powershell
# Terminal 1 – máy chủ (cổng 5200):
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200

# Terminal 2 – máy khách:
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

- **Kết quả chạy thực tế trên `BookGraphql.Client`:**
  - Truy vấn 1 (`id`, `title`): trả về `200 OK`, mỗi cuốn sách trong `data.books` chỉ có đúng 2 khóa `"id"` và `"title"`.
  - Truy vấn 2 (`id`, `title`, `author`, `year`, `genre`): cùng URL `POST /graphql`, trả về `200 OK` với đủ 5 khóa.
  - Truy vấn 3 (`id`, `price`): trả về `400 Bad Request` với thông báo `"Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre"`, máy khách kiểm tra `IsSuccessStatusCode` trước nên in lỗi rõ ràng mà không đọc `Data`.

![Kết quả chạy BookGraphql.Client](anh/book-client.png)

### 2.3. Bảng phá thử `BookGraphql` (6 dòng — dự đoán trước khi chạy)

| # | Thao tác | Dự đoán trước khi chạy | Kết quả thật (đã chạy) | Giải thích |
| :-: | :--- | :--- | :--- | :--- |
| 1 | Truy vấn `{ books { Title } }` | Báo lỗi `400` vì không nhận chữ hoa `Title` | `400 Bad Request`: `{"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"]}` | Đối chiếu tập trường dùng `StringComparer.Ordinal` nên phân biệt hoa thường; lược đồ quy ước `camelCase` (`title`). |
| 2 | Truy vấn `{ book(id: 3) { title } }` | Báo lỗi `400` vì không khớp mẫu `books { ... }` | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { books { id title } }."]}` | Bản học tập dùng Regex tìm `books { ... }`, chưa hỗ trợ điểm vào `book(id: ...)` hay argument. |
| 3 | Thân `{"query": ""}` | Báo lỗi `400` ở bước kiểm tra rỗng | `400 Bad Request`: `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Nấc 1 trong `ExecuteQuery` chặn `string.IsNullOrWhiteSpace(query)` trước khi phân tích cú pháp. |
| 4 | Gọi `GET /graphql?query={books{id}}` | Báo lỗi `405` sai phương thức HTTP | `405 Method Not Allowed` (`Allow: POST`, `Content-Length: 0`) | Điểm cuối chỉ ánh xạ bằng `app.MapPost("/graphql", ...)`. |
| 5 | Gửi `POST /graphql` với `Content-Type: text/plain` | Báo lỗi `415` vì thiếu `application/json` | `415 Unsupported Media Type` (`Content-Length: 0`) | Model binding `GraphqlRequest` của ASP.NET Core yêu cầu `Content-Type: application/json`. |
| 6 | Tắt máy chủ `5200` rồi chạy `BookGraphql.Client` | Máy khách gặp lỗi kết nối TCP tới cổng `5200` | `Loi mang (HttpRequestException): No connection could be made because the target machine actively refused it. (localhost:5200)` | Hai tiến trình chạy độc lập qua HTTP; `SendQueryAsync` bắt `HttpRequestException` nên báo lỗi gọn gàng, không sập. |

![Phá thử BookGraphql qua curl và khi tắt máy chủ](anh/book-phathu.png)

---

## 3. Phần 3 — `EduSubmit GraphQL` (`GraphqlSubmissionSystem`, Cổng `5000`)

### 3.1. Thiết kế (5 câu hỏi thiết kế GraphQL — Slide 52)

1. **Màn hình cần trường nào?**
   - Màn hình *Danh sách bài tập (sinh viên)* cần 3 trường gọn: `id`, `title`, `isOpen`.
   - Màn hình *Bảng điều khiển giảng viên* cần 4 trường: `id`, `title`, `dueDate`, `submissionCount`.
   - Màn hình *Bài tập mở rộng BT1* cần: `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - Kiểu `Assignment` gồm: `id: ID!`, `title: String!`, `description: String`, `dueDate: String`, `isOpen: Boolean!`, `maxPoints: Int!`, `submissionCount: Int!`; một `Assignment` có danh sách `List<Submission>` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   - `Query.assignments` (không tham số trong bản tối giản học tập), tiếp nhận qua điểm cuối duy nhất `POST /graphql` (cổng `5000`). Giữ thêm `GET /api/assignments` (REST) để đối chiếu kích thước byte và đo hiệu năng BT3.
4. **Resolver lấy dữ liệu từ đâu?**
   - `ShapeAssignment` đọc thẳng 5 thuộc tính (`id`, `title`, `description`, `isOpen`, `maxPoints`) từ `record Assignment`; định dạng `dueDate` (`DateOnly`) sang chuỗi `"yyyy-MM-dd"`; và **tính động trường `submissionCount`** bằng `assignment.Submissions.Count` ngay trên máy chủ.
5. **Lỗi và giới hạn?**
   - Kiểm tra 3 nấc: truy vấn rỗng $\rightarrow$ `400`, không khớp `assignments { ... }` $\rightarrow$ `400`, có trường ngoài `SupportedAssignmentFields` $\rightarrow$ `400` kèm `errors`. Hợp lệ $\rightarrow$ `200 OK` kèm `data`.

### 3.2. Giải thích kỹ thuật (Slide 38 & Slide 64)

- **Vì sao máy chủ dùng `Dictionary<string, object?>` trong `ShapeBook` / `ShapeAssignment`?**
  - Trong GraphQL, tập trường trả về thay đổi theo từng truy vấn của máy khách (lúc chỉ lấy `id, title, isOpen`, lúc lấy `id, title, dueDate, submissionCount`). Nếu trả về một `record`/`class` C# cố định, `System.Text.Json` sẽ tuần tự hóa **tất cả** thuộc tính (các trường không dùng sẽ thành `null` hoặc giá trị mặc định, vẫn gây thừa khóa).
  - Dùng `Dictionary<string, object?>` chỉ đưa đúng những khóa nằm trong `requestedFields` vào từ điển $\rightarrow$ JSON trả về chỉ chứa đúng các khóa máy khách đã hỏi, không thừa, không lẫn khóa rác.
- **Vì sao máy khách dùng `JsonElement?` trong `GraphqlResponse(JsonElement? Data, string[]? Errors)`?**
  - Vì hình dạng JSON trong `data` phụ thuộc hoàn toàn vào từng truy vấn cụ thể (màn hình sinh viên khác màn hình giảng viên), máy khách không thể (và không nên) ép cứng một DTO duy nhất cho mọi truy vấn. `JsonElement?` cho phép đọc động các thuộc tính thực sự tồn tại trong phản hồi hoặc tuần tự hóa/hiển thị trực tiếp cấu trúc JSON mà máy chủ trả về.
- **Cải tiến `[JsonIgnore]` trên `GraphqlResponse.HasErrors` (Slide 38):**
  - Thuộc tính `public bool HasErrors` chỉ dùng nội bộ ở server để rẽ nhánh `Results.BadRequest(response)` / `Results.Ok(response)`. Gắn `[JsonIgnore]` giúp JSON trả về giữ đúng chuẩn tối giản `{"data": ..., "errors": ...}`, không bị lọt khóa `"hasErrors"` ra ngoài.
- **Chọn REST hay GraphQL cho EduSubmit?**
  - **Không bỏ REST — kết hợp cả hai theo nhu cầu từng màn hình:**
    - Giữ **REST** (`GET/POST /api/...`) cho các thao tác cốt lõi, ranh giới tài nguyên rõ ràng và ít đổi (tạo bài tập, nộp bài `POST /api/assignments/{id}/submissions` $\rightarrow$ `201 + Location`, đọc trạng thái lượt nộp `GET /api/submissions/{id}` làm nguồn sự thật sau khi SignalR đẩy thông báo, hoặc các endpoint cần đệm HTTP/CDN theo URL).
    - Dùng **GraphQL** (`POST /graphql`) cho các màn hình tổng hợp nhiều tổ hợp trường hoặc thiết bị băng thông hạn chế (danh sách bài tập gọn trên điện thoại, bảng điều khiển giảng viên cần `submissionCount`, tỉ lệ hoàn thành, sinh viên trễ hạn trong 1 lượt đi–về).

### 3.3. Chạy `Submission.GraphqlApi` & `Submission.GraphqlClient` (2 màn hình, BT1, lỗi, đo byte & BT3)

```powershell
# Terminal 1 – máy chủ (cổng 5000):
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2 – máy khách:
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

- **Kết quả thực tế thu được:**
  1. **Màn hình danh sách SV** (`id, title, isOpen`): chỉ trả về 3 trường mỗi bài tập.
  2. **Màn hình bảng điều khiển GV** (`id, title, dueDate, submissionCount`): cùng URL `/graphql`, trả về `dueDate` và trường tính toán `submissionCount` (`2`, `1`, `0`).
  3. **BT1 (`id, title, maxPoints`)**: trả về `maxPoints: 10` cho cả 3 bài tập.
  4. **Truy vấn lỗi (`id, score`)**: trả `Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount`.
  5. **So sánh kích thước phản hồi (màn hình danh sách):**
     - `REST GET /api/assignments`: **`641 byte`** (trả đủ 7 trường gồm cả `description`, `dueDate`, `maxPoints`, mảng `submissions`).
     - `GraphQL POST /graphql` (`id, title, isOpen`): **`189 byte`** $\rightarrow$ **giảm `452 byte` (tiết kiệm `70.5%` băng thông)** so với REST!
  6. **BT3 — Đo hiệu năng 10 lần gọi (`id, title`):**

| Phương thức (10 lần gọi `id, title`) | Tổng kích thước (byte) | Thời gian đo thực tế (ms) | Nhận xét |
| :--- | :---: | :---: | :--- |
| `REST GET /api/assignments` $\times 10$ | `6410 byte` (`641 B/lần`) | `4.61 ms` | Payload lớn gấp `4.39` lần vì gửi toàn bộ trường và mảng `submissions`. |
| `GraphQL POST /graphql` $\times 10$ | `1460 byte` (`146 B/lần`) | `4.99 ms` | Payload nhỏ hơn `~4.4` lần (`-77.2%` byte). Trên cùng máy (`localhost`), độ trễ mạng $\approx 0$ nên thời gian xấp xỉ nhau (GraphQL nhỉnh hơn chút do phân tích chuỗi truy vấn và `ShapeAssignment`); trên mạng di động có độ trễ/băng thông hẹp, payload nhỏ hơn nhiều sẽ giúp tải nhanh và tiết kiệm pin hơn. |

![Kết quả chạy Submission.GraphqlClient](anh/edusubmit-client.png)

### 3.4. Bảng phá thử `EduSubmit GraphQL` (đủ 8 ca — dự đoán trước khi chạy)

Tất cả 15 ca kiểm thử (bao gồm 8 ca phá thử bên dưới) đều có sẵn trong [`GraphqlSubmissionSystem/requests.http`](GraphqlSubmissionSystem/requests.http).

| # | Thao tác (`requests.http`) | Dự đoán trước khi chạy | Kết quả thật (đã chạy) | Giải thích |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `{ assignments { Title } }` | `400` báo không hỗ trợ `Title` | `400 Bad Request`: `{"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount"]}` | `SupportedAssignmentFields` kiểm tra bằng `StringComparer.Ordinal` nên phân biệt hoa thường. |
| 2 | `{ assignments { title submissions { status } } }` | `400` báo sai dạng truy vấn | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}` | Regex `ParseAssignmentFields` chỉ bắt `[A-Za-z\s]+?` trong một cặp `{ }`, chưa hỗ trợ truy vấn lồng nhiều cấp. |
| 3 | `{ assignment(id: 1) { title } }` | `400` báo sai dạng truy vấn | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}` | Bản học tập chưa hỗ trợ điểm vào `assignment(id: ...)` hay argument; cần bộ phân tích cú pháp chuẩn (như Hot Chocolate). |
| 4 | `{ assignments { id id title } }` | `200`, khóa `id` chỉ xuất hiện 1 lần | `200 OK`: `{"data":{"assignments":[{"id":1,"title":"Bai tap REST API"},...]},"errors":null}` | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` loại bỏ tên trường lặp. |
| 5 | `query { banana { id } assignments { id } }` | `200`, bỏ qua `banana` và trả `assignments` | `200 OK`: `{"data":{"assignments":[{"id":1},{"id":2},{"id":3}]},"errors":null}` | Regex chỉ tìm khối `assignments { ... }` nên bỏ qua `banana { id }` phía trước; đây là hạn chế minh họa lý do dự án thật phải dùng parser chuẩn. |
| 6 | `POST /graphql` với `Content-Type: text/plain` | `415 Unsupported Media Type` | `415 Unsupported Media Type` (`Content-Length: 0`) | Minimal API model binding `GraphqlRequest` yêu cầu header `Content-Type: application/json`. |
| 7 | `GET /graphql?query={assignments{id}}` | `405 Method Not Allowed` | `405 Method Not Allowed` (`Allow: POST`, `Content-Length: 0`) | Server chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| 8 | Thân `{"q": "query { assignments { id } }"}` | `400` báo truy vấn không được rỗng | `400 Bad Request`: `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Khóa JSON `"q"` không khớp thuộc tính `Query` của `GraphqlRequest` nên `request.Query` là `null`, bị chặn ở nấc 1. |

![Kết quả 15 ca kiểm thử EduSubmit requests.http](anh/edusubmit-phathu.png)

- **Kiểm thử tắt máy chủ `Submission.GraphqlApi`:** khi cổng `5000` đóng, `Submission.GraphqlClient` bắt `HttpRequestException` tại mọi hàm gọi và in thông báo lỗi kết nối rõ ràng mà không văng ngoại lệ chưa xử lý:

![Submission.GraphqlClient khi máy chủ chưa chạy](anh/edusubmit-loi-ket-noi.png)

### 3.5. BT4 — Thiết kế lược đồ SDL cho bảng điều khiển giảng viên

```graphql
type Student {
  code: String!
  fullName: String!
}

type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  maxPoints: Int!
  submissionCount: Int!
  gradedRate: Float!         # Tỉ lệ đã chấm (0.0 .. 1.0)
  lateStudents: [Student!]!  # Danh sách sinh viên nộp trễ hạn
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```

- **Truy vấn 1 lượt đi–về cho màn hình bảng điều khiển giảng viên:**

```graphql
query {
  dashboard(courseId: "PTUDPT") {
    id
    title
    dueDate
    submissionCount
    gradedRate
    lateStudents {
      code
      fullName
    }
  }
}
```

---

## 4. Trả lời 3 câu hỏi đầu giờ (Slide 3 & Slide 66) và Ôn tập Chương 4

1. **Cùng một danh sách bài tập, điện thoại cần 2 trường, trang giảng viên cần 5 trường. Một API có phục vụ được cả hai mà không thừa, không thiếu không?**
   - **Được**, nếu dùng **GraphQL**: cả hai màn hình cùng gọi một điểm cuối `POST /graphql`, mỗi màn hình tự liệt kê đúng các trường mình cần trong thân truy vấn. Máy chủ giữ hợp đồng qua lược đồ và trả JSON đúng hình dạng đã hỏi (đã kiểm chứng thực tế trên cả `BookGraphql` và `EduSubmit`: cùng `POST /graphql`, màn hình SV chỉ nhận `189 byte` gồm 3 trường thay vì `641 byte` của REST).
2. **Màn hình chi tiết lượt nộp cần dữ liệu từ 4 tài nguyên (bài tập, sinh viên, lượt nộp, điểm). Phải gọi máy chủ mấy lần?**
   - Với **REST thuần**: cần **4 lượt đi–về** (`/api/assignments/{id}`, `/api/users/{code}`, `/api/submissions/{id}`, `/api/submissions/{id}/result`), nếu tuần tự mất $4 \times 100\text{ ms} \approx 400\text{ ms}$ (trừ khi viết endpoint gộp riêng gây phình điểm cuối).
   - Với **GraphQL**: chỉ cần **1 lượt đi–về** bằng truy vấn lồng `submission(id) { status score assignment { title } student { code fullName } }`; máy chủ tự ghép các tài nguyên qua resolver.
3. **Đã có REST rồi, khi nào mới đáng thêm GraphQL? Có nên bỏ REST không?**
   - **Chỉ thêm GraphQL khi** hệ thống có nhiều màn hình/nhiều loại máy khách (web, iOS, Android) cần các tổ hợp dữ liệu lồng nhau khác nhau hoặc chạy trên mạng di động băng thông hạn chế.
   - **Không bỏ REST**: giữ REST cho các thao tác cốt lõi (tạo/cập nhật tài nguyên, upload tệp multipart, nguồn sự thật `GET /api/submissions/{id}`) vì hợp đồng đơn giản, dễ viết tài liệu và tận dụng tốt bộ nhớ đệm HTTP (`ETag`, `Cache-Control`, CDN) vốn khó làm với `POST /graphql`.
- **Ghi chú cái giá của GraphQL (Slide 22 & 67):** Cần tránh vấn đề **N+1 truy vấn CSDL** bằng **DataLoader** (gom nhiều truy vấn con thành `WHERE Id IN (...)`) và bảo vệ máy chủ trước truy vấn quá sâu/nặng bằng cách giới hạn độ sâu (`MaxDepth`), giới hạn độ phức tạp và timeout thực thi, cũng như dùng thư viện chuẩn như **Hot Chocolate** hoặc **GraphQL.NET** trong dự án thực tế.
