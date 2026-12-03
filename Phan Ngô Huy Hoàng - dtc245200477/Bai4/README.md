# BÀI 4: CÁC KIỂU API PHÍA MÁY KHÁCH – REST VÀ GRAPHQL

- **Họ và tên:** Phan Ngô Huy Hoàng
- **Mã sinh viên:** `dtc245200477`
- **Lớp:** CNTT K23C – Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)
- **Môn học:** Phát triển ứng dụng phân tán
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây

---

## 1. Cấu trúc thư mục

```text
Phan Ngô Huy Hoàng - dtc245200477/
└── Bai4/
    ├── README.md                          # Thiết kế, giải thích kỹ thuật, bảng phá thử & kết quả chạy
    ├── anh/                               # Thư mục lưu ảnh chụp màn hình terminal & requests.http
    ├── BookGraphql/                       # Phần 2: Máy chủ & máy khách GraphQL tối giản (cổng 5200)
    │   ├── BookGraphql.slnx
    │   ├── .gitignore
    │   ├── requests.http                  # 8 ca kiểm thử REST Client
    │   └── src/
    │       ├── BookGraphql.Api/           # Program.cs
    │       └── BookGraphql.Client/        # Program.cs
    └── GraphqlSubmissionSystem/           # Phần 3: EduSubmit GraphQL + REST đối chiếu (cổng 5000)
        ├── GraphqlSubmissionSystem.slnx
        ├── .gitignore
        ├── requests.http                  # 12 ca kiểm thử REST Client
        └── src/
            ├── Submission.GraphqlApi/     # Program.cs, SimpleGraphqlExecutor.cs (có BT1 maxPoints)
            └── Submission.GraphqlClient/  # Program.cs (2 màn hình, BT1, lỗi 400, đo byte REST vs GraphQL)
```

---

## 2. Giải thích & Thiết kế (Tiêu chí 3)

### 2.1. Trả lời 3 câu hỏi đầu giờ (Slide 3 & 66)

| STT | Câu hỏi | Câu trả lời |
|:---:|:---|:---|
| **1** | **Cùng một danh sách bài tập, điện thoại cần 2–3 trường, trang giảng viên cần 4–5 trường. Một API có phục vụ được cả hai mà không thừa, không thiếu?** | **Được**, nếu sử dụng **GraphQL** để máy khách tự chỉ định danh sách trường muốn lấy trong thân truy vấn. Cùng một điểm cuối `POST /graphql`, điện thoại hỏi `{ assignments { id title isOpen } }` sẽ chỉ nhận đúng 3 trường, còn trang giảng viên hỏi `{ assignments { id title dueDate submissionCount } }` sẽ nhận đúng 4 trường — không thừa (no over-fetching), không thiếu. |
| **2** | **Màn hình chi tiết lượt nộp cần dữ liệu từ 4 tài nguyên. Phải gọi máy chủ mấy lần?** | Với **REST thuần**, mỗi tài nguyên gắn một URI (`/api/assignments/{id}`, `/api/users/{code}`, `/api/submissions/{id}`, `/api/submissions/{id}/result`), nên máy khách phải gọi **4 lượt đi–về** (tốn ~400 ms nếu mỗi lượt mất 100 ms). Với **GraphQL**, máy khách chỉ cần gửi **1 truy vấn lồng duy nhất** (`1 lượt đi–về` ~100 ms), máy chủ sẽ tự phân giải và ghép 4 khối dữ liệu trước khi trả về. |
| **3** | **Đã có REST rồi, khi nào mới đáng thêm GraphQL? Có nên bỏ REST không?** | Chỉ đáng thêm GraphQL khi hệ thống có **nhiều màn hình hoặc nhiều loại máy khách** (web, iOS, Android) cần những tổ hợp dữ liệu lồng nhau khác nhau, hoặc thiết bị di động băng thông hạn chế. **Không nên bỏ REST**: giữ REST cho các thao tác cốt lõi có hợp đồng cố định, tải tệp (`POST multipart`) và các API đọc cần tận dụng bộ nhớ đệm HTTP/CDN; dùng GraphQL cho các màn hình đọc tổng hợp linh hoạt. |

---

### 2.2. Khung 5 câu hỏi thiết kế GraphQL cho EduSubmit (Slide 28 & 52)

1. **Màn hình cần trường nào?**
   - *Màn hình danh sách gọn cho sinh viên:* `id`, `title`, `isOpen`.
   - *Màn hình bảng điều khiển giảng viên:* `id`, `title`, `dueDate`, `submissionCount`.
   - *Mở rộng BT1 (điểm tối đa bài tập):* `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `type Assignment { id: ID!, title: String!, description: String, dueDate: String, isOpen: Boolean!, maxPoints: Int!, submissionCount: Int!, submissions: [Submission!]! }`
   - `type Submission { studentCode: String!, status: String! }`
   - Quan hệ `1 - N`: Một `Assignment` có danh sách nhiều `Submission`.
3. **Điểm vào ở đâu?**
   - Trường gốc `assignments` trong `type Query` (bài cơ bản không nhận tham số), truy cập qua duy nhất một điểm cuối `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - 5 trường `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc trực tiếp từ thuộc tính của `record Assignment` trong bộ nhớ (`List<Assignment>`).
   - 1 trường định dạng `dueDate`: chuyển đổi `DateOnly` $\rightarrow$ chuỗi `"yyyy-MM-dd"` khớp kiểu `String`.
   - 1 trường tính toán động `submissionCount`: lấy từ `assignment.Submissions.Count` để máy khách không phải tải toàn bộ danh sách lượt nộp về tự đếm.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng (`null`/khoảng trắng), sai cú pháp `assignments { ... }`, hoặc hỏi trường không nằm trong `SupportedAssignmentFields` (phân biệt hoa/thường theo `StringComparer.Ordinal`) $\rightarrow$ trả về `HTTP 400 Bad Request` kèm JSON `{ "data": null, "errors": ["..."] }`.
   - Truy vấn hợp lệ $\rightarrow$ trả về `HTTP 200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

---

### 2.3. Vì sao máy chủ dùng `Dictionary<string, object?>` và máy khách dùng `JsonElement`?

- **Ở máy chủ (`Dictionary<string, object?>` trong `ShapeBook` / `ShapeAssignment`):**
  - Nếu trả về một `record` hoặc DTO C# cố định (như `Assignment`), trình tuần tự hóa JSON (`System.Text.Json`) sẽ luôn xuất ra **toàn bộ tất cả thuộc tính** của đối tượng (hoặc xuất ra `null` cho trường không dùng), làm mất ý nghĩa chọn trường của GraphQL.
  - Khi dùng `Dictionary<string, object?>`, máy chủ chỉ đưa vào từ điển **đúng những khóa (key) có trong danh sách `requestedFields`**. Trường nào máy khách không hỏi sẽ **không tồn tại khóa đó trong JSON trả về** (chứ không phải giá trị `null`), giúp giảm tối đa dung lượng bản tin.
- **Ở máy khách (`JsonElement?` trong `GraphqlResponse`):**
  - Vì mỗi màn hình (sinh viên, giảng viên, BT1...) gửi một truy vấn khác nhau và nhận về một hình dạng JSON hoàn toàn khác nhau từ cùng một URL `POST /graphql`, việc tạo hàng loạt lớp DTO cố định cho từng truy vấn sẽ rất cồng kềnh và làm tái diễn nhược điểm phụ thuộc cứng vào hình dạng dữ liệu.
  - Dùng `JsonElement?` cho phép máy khách **đọc cấu trúc JSON động** tại thời điểm chạy mà không cần khai báo trước DTO cho từng tổ hợp trường, chỉ cần kiểm tra `!response.IsSuccessStatusCode` / `errors` trước khi đọc `data`.

---

### 2.4. Chọn REST hay GraphQL cho EduSubmit & So sánh 7 tiêu chí (Slide 21 & 23)

**So sánh 7 tiêu chí:**

| Tiêu chí | REST (Bài 2) | GraphQL (Bài 4) |
|:---|:---|:---|
| **1. Điểm cuối** | Nhiều URI, mỗi tài nguyên một điểm cuối (`/api/assignments`, `/api/submissions/{id}`) | Một điểm cuối duy nhất cho mọi truy vấn (`POST /graphql`) |
| **2. Hình dạng dữ liệu** | Máy chủ quyết định cố định cho từng URL | Máy khách tự chỉ định trường cần lấy trong truy vấn |
| **3. Quan hệ tài nguyên** | Gọi nhiều điểm cuối rời rạc hoặc tự chế `?include=` | Lồng trực tiếp các kiểu quan hệ vào trong một truy vấn |
| **4. Phiên bản API** | Dùng `/v2/` hoặc tham số phiên bản khi thay đổi lớn | Thêm trường mới linh hoạt, đánh dấu trường cũ `@deprecated` |
| **5. Bộ nhớ đệm HTTP** | Tận dụng trực tiếp `ETag`, `Cache-Control`, CDN cho `GET` | Hầu hết dùng `POST /graphql`, phải tự cấu hình bộ đệm phía máy khách |
| **6. Công cụ kiểm thử** | `curl`, tệp `.http`, Postman, Swagger | GraphiQL, Nitro, Apollo Studio, tệp `.http` |
| **7. Đường cong học tập** | Thấp, quen thuộc với chuẩn web HTTP | Cần học ngôn ngữ định nghĩa lược đồ SDL, cú pháp truy vấn, resolver |

- **2 tiêu chí REST thắng trên EduSubmit:** *Bộ nhớ đệm HTTP* (lấy đề bài/danh sách bài tập tĩnh bằng `GET` dễ cache trên trình duyệt/CDN) và *Đường cong học tập / thao tác ghi cố định* (`POST /api/submissions` hay tải file bài làm `multipart` chỉ là một hành động cố định, không cần chọn trường).
- **2 tiêu chí GraphQL thắng trên EduSubmit:** *Hình dạng dữ liệu* (một endpoint phục vụ cả app điện thoại lẫn web giảng viên, giảm 70,5% dung lượng byte) và *Quan hệ tài nguyên* (màn hình chi tiết lượt nộp gom bài tập + sinh viên + lượt nộp + điểm trong 1 lượt đi–về thay vì 4 lượt).

**Kiến trúc kết hợp cho EduSubmit:**
- Giữ **REST** cho các thao tác cốt lõi có hợp đồng rõ ràng: tạo bài tập, nộp bài (`POST`), đọc trạng thái chính thức sau khi rớt mạng (`GET /api/submissions/{id}`), upload tệp bài nộp.
- Dùng **GraphQL (`POST /graphql`)** cho các màn hình đọc tổng hợp linh hoạt: danh sách bài tập gọn nhẹ cho ứng dụng di động sinh viên và bảng điều khiển thống kê đa chiều cho giảng viên.
- Giữ **SignalR (`/hubs/submissions`)** để máy chủ chủ động đẩy cập nhật trạng thái chấm bài theo thời gian thực.

---

### 2.5. Giải thích các câu hỏi kiểm tra & Bài tập ôn tập (Slide 17, 24, 61, 63, 67)

1. **Phân biệt `[String]!` và `[String!]` trong SDL (Slide 17):**
   - `[String]!`: Danh sách **không được `null`** (ít nhất là mảng rỗng `[]`), nhưng các phần tử bên trong danh sách **có thể `null`** (ví dụ: `["A", null, "B"]`).
   - `[String!]`: Bản thân danh sách **có thể `null`**, nhưng nếu danh sách tồn tại thì từng phần tử bên trong **không được `null`**.
2. **Chọn REST hay GraphQL cho 4 tình huống (Slide 24–25):**
   - **A (API công khai tra cứu danh sách môn học):** Chọn **REST** — hợp đồng đơn giản cho bên thứ ba, dữ liệu ít đổi, tận dụng tốt bộ nhớ đệm CDN.
   - **B (Ứng dụng di động 12 màn hình, mỗi màn ghép 3–5 tài nguyên):** Chọn **GraphQL** — giảm truy xuất thừa và giảm số lượt đi–về trên mạng di động yếu.
   - **C (Dịch vụ nhận tệp bài nộp zip 20 MB):** Chọn **REST** — tải tệp là thao tác cố định (`POST multipart/form-data`), không cần chọn trường.
   - **D (Bảng điều khiển giảng viên: lượt nộp, tỉ lệ chấm, sinh viên trễ hạn):** Chọn **GraphQL** — tổ hợp nhiều dữ liệu lồng nhau và thường xuyên thay đổi theo yêu cầu giao diện.
3. **BT4 – Lược đồ SDL cho Bảng điều khiển Giảng viên (Slide 61 & 63):**
   ```graphql
   type Assignment {
     id: ID!
     title: String!
     dueDate: String!
     submissionCount: Int!
     gradedRate: Float!         # Tỉ lệ bài đã chấm (0.0 .. 1.0)
     lateStudents: [Student!]!  # Danh sách sinh viên nộp trễ hạn
   }

   type Student {
     code: String!
     fullName: String!
   }

   type Query {
     dashboard(courseId: ID!): [Assignment!]!
   }
   ```
4. **Vấn đề N+1 và cách giải quyết (Slide 22 & 67):**
   - **Khái niệm:** Khi truy vấn danh sách `N` bài tập kèm danh sách `submissions` lồng bên trong, máy chủ chạy 1 truy vấn lấy `N` bài tập, rồi resolver của trường `submissions` lại chạy lặp thêm `N` lần truy vấn CSDL riêng lẻ cho từng bài tập $\rightarrow$ tổng cộng `N + 1` lượt truy vấn CSDL gây nghẽn cổ chai.
   - **Cách giải quyết:** Sử dụng **DataLoader** để gom các khóa ngoại (`AssignmentId`) trong cùng một lượt thực thi thành **1 truy vấn gộp duy nhất** (`WHERE AssignmentId IN (1, 2, ...)`), giảm từ `N + 1` xuống còn `2` truy vấn.
5. **Tại sao truy vấn chứa trường lạ phải báo lỗi `400` thay vì trả hết dữ liệu cho máy khách tự lọc? (Slide 67):**
   - Nếu trả hết dữ liệu sẽ gây ra **truy xuất thừa (over-fetching)** và có nguy cơ **rò rỉ dữ liệu nhạy cảm** không nằm trong hợp đồng lược đồ. Việc kiểm tra theo lược đồ và từ chối ngay trước bước thực thi resolver giúp bảo vệ máy chủ và buộc máy khách sửa đúng hợp đồng.
6. **3 chiến lược bảo vệ máy chủ GraphQL khỏi truy vấn quá sâu, quá nặng (Slide 22 & 67):**
   - **Giới hạn độ sâu truy vấn (Depth Limiting):** Chặn các truy vấn lồng nhau quá sâu vượt ngưỡng cho phép (ví dụ tối đa 3–4 cấp để tránh vòng lặp `assignment -> submissions -> assignment -> ...`).
   - **Giới hạn độ phức tạp / chi phí truy vấn (Query Complexity / Cost Analysis):** Gán trọng số cho từng trường (đặc biệt là danh sách trả về nhiều phần tử) và từ chối thực thi nếu tổng điểm phức tạp vượt quá ngưỡng quy định.
   - **Giới hạn thời gian thực thi & phân trang bắt buộc (Timeout + Pagination + Persisted Queries):** Đặt timeout cho truy vấn, bắt buộc dùng phân trang (`first`/`limit`) trên các danh sách lớn, hoặc chỉ cho phép chạy các truy vấn đã đăng ký trước (Persisted Queries) ở môi trường sản xuất.

---

## 3. Bảng Phá Thử (Tiêu chí 4 – đã chạy kiểm chứng thực tế)

### 3.1. Phá thử trên `BookGraphql` (Cổng 5200)

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|:---|:---|:---|:---|
| Truy vấn `{ books { id title } }` | `200 OK`, trả về 5 cuốn chỉ có `id`, `title` | `200 OK`, JSON `data.books` mỗi phần tử đúng 2 khóa `id`, `title` | Máy khách chọn trường, `ShapeBook` chỉ nạp 2 khóa vào `Dictionary`. |
| Truy vấn `{ books { id title price } }` | `400 Bad Request` báo lỗi trường `price` | `Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre.` | Dừng ở nấc 3 của `ExecuteQuery`, từ chối trước khi chạm dữ liệu. |
| Gọi `GET http://localhost:5200/graphql` | `405 Method Not Allowed` | `HTTP 405 Method Not Allowed` | API chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| Tắt máy chủ rồi chạy `BookGraphql.Client` | Báo lỗi kết nối bị từ chối, không crash | In thông báo bắt bởi `catch (HttpRequestException)`: từ chối kết nối tại `localhost:5200` | Hai tiến trình độc lập; máy khách bắt ngoại lệ kết nối an toàn. |

### 3.2. Phá thử trên `EduSubmit GraphQL` (`GraphqlSubmissionSystem`, Cổng 5000)

| Thao tác (`requests.http` / PowerShell) | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|:---|:---|:---|:---|
| `POST` `{ assignments { Title } }` (sai hoa thường) | `400` báo `Title` không hỗ trợ | `400` `{"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount."]}` | Kiểm tra tên trường dùng `StringComparer.Ordinal` phân biệt chữ hoa và chữ thường. |
| `POST` `{ assignments { title submissions { status } } }` | `400` báo sai dạng truy vấn | `400` `{"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}` | Bản học tập dùng Regex 1 cấp nên chưa hỗ trợ truy vấn lồng (giống giải thích BT2 dùng đệ quy). |
| `POST` `{ assignment(id: 1) { title } }` | `400` báo sai dạng truy vấn | `400` `{"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}` | Bản học tập chưa hỗ trợ trường `assignment` nhận `argument`. |
| `POST` `{ assignments { id id title } }` | `200` chỉ trả `id` một lần | `200` `{"data":{"assignments":[{"id":1,"title":"Bai tap REST API"}, ...]},"errors":null}` | Hàm `ParseAssignmentFields` dùng `.Distinct(StringComparer.Ordinal)` loại bỏ trường trùng. |
| `POST` thiếu header `Content-Type: application/json` | `415 Unsupported Media Type` | `415 Unsupported Media Type` | Model binding `(GraphqlRequest request)` của ASP.NET Core yêu cầu `application/json`. |
| `GET /graphql?query={assignments{id}}` | `405 Method Not Allowed` | `405 Method Not Allowed` | Điểm cuối chỉ đăng ký bằng `MapPost("/graphql", ...)`. |
| `POST` thân JSON sai tên khóa `{"q": "{ assignments { id } }"}` | `400` báo truy vấn không được rỗng | `400` `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Khóa `"q"` không khớp thuộc tính `Query` nên `request.Query == null`, bị chặn ở nấc 1. |

---

## 4. Kết quả chạy thực tế & So sánh Byte REST vs GraphQL

### 4.1. Kết quả `BookGraphql.Client` (chạy thật ngày 03/12/2026)

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "Clean Architecture" },
    { "id": 4, "title": "Building Microservices" },
    { "id": 5, "title": "GraphQL in Action" }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth", "author": "Jon Skeet", "year": 2019, "genre": "Programming" },
    ...
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre.
```

### 4.2. Kết quả `Submission.GraphqlClient` & Đo Byte (chạy thật ngày 03/12/2026)

```text
Truy van gon cho danh sach bai tap (sinh vien)
----------------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "isOpen": true },
    { "id": 2, "title": "Bai tap SignalR", "isOpen": true },
    { "id": 3, "title": "Bai tap GraphQL", "isOpen": false }
  ]
}

Truy van cho bang dieu khien giang vien
---------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "dueDate": "2026-03-15", "submissionCount": 2 },
    { "id": 2, "title": "Bai tap SignalR", "dueDate": "2026-03-22", "submissionCount": 1 },
    { "id": 3, "title": "Bai tap GraphQL", "dueDate": "2026-03-29", "submissionCount": 0 }
  ]
}

BT1 - Truy van them truong maxPoints
------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 10 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 10 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 15 }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount.

So sanh kich thuoc phan hoi cho man hinh danh sach
--------------------------------------------------
REST    GET  /api/assignments : 641 byte (du moi truong)
GraphQL POST /graphql         : 189 byte (id, title, isOpen)
GraphQL nhe hon REST          : 70,5%
```

### 4.3. Ảnh minh chứng kết quả chạy thực tế

1. **Build cả 2 solution `BookGraphql.slnx` và `GraphqlSubmissionSystem.slnx` thành công (`Build succeeded`):**
   ![buoc1-build](anh/buoc1-build.jpg)

2. **Khởi chạy máy chủ `BookGraphql.Api` tại cổng `http://localhost:5200`:**
   ![book-api](anh/book-api.jpg)

3. **Chạy máy khách `BookGraphql.Client` (trả kết quả rút gọn, đầy đủ và bắt lỗi 400 trường `price`):**
   ![book-client](anh/book-client.jpg)

4. **Khởi chạy máy chủ `Submission.GraphqlApi` tại cổng `http://localhost:5000`:**
   ![edusubmit-api](anh/edusubmit-api.jpg)

5. **Chạy máy khách `Submission.GraphqlClient` (2 màn hình + BT1 `maxPoints` + lỗi 400 trường `score` + đo byte `641` vs `189`, nhẹ hơn `70,5%`):**
   ![edusubmit-client](anh/edusubmit-client.jpg)

6. **Kiểm thử phá thử qua `curl` (kiểm tra lỗi 400, thiếu header, gọi sai phương thức `GET /graphql` trả về `405 Method Not Allowed`):**
   ![edusubmit-phathu](anh/edusubmit-phathu.jpg)
