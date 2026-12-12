# BÁO CÁO THỰC HÀNH BÀI 4: CÁC KIỂU API PHÍA MÁY KHÁCH — REST VÀ GRAPHQL

Thư mục `Bai4` được chia thành 2 bài thực hành độc lập theo đúng lộ trình trên slide:
1. **`BookGraphql`** (Phần 2 · Slide 30–49): Máy chủ và máy khách GraphQL tối giản cho miền dữ liệu Sách (cổng `5200`).
2. **`GraphqlSubmissionSystem`** (Phần 3 · Slide 50–64): Áp dụng GraphQL vào hệ thống **EduSubmit** với điểm cuối `/graphql`, `SimpleGraphqlExecutor`, trường tính ra `submissionCount`, trường mở rộng `maxPoints` (BT1), và đo so sánh kích thước phản hồi REST vs GraphQL (cổng `5000`).

---

## PHẦN I: BÀI 1 — `BookGraphql`

### 1. Cấu trúc thư mục
```text
BookGraphql/
├─ BookGraphql.slnx
├─ .gitignore
├─ requests.http
└─ src/
   ├─ BookGraphql.Api/       (Program.cs — cổng 5200)
   └─ BookGraphql.Client/    (Program.cs — console client)
```

### 2. Lược đồ SDL và cài đặt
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
* Kiểu C#: `record Book(int Id, string Title, string Author, int Year, string Genre);` với 5 cuốn sách mẫu trong bộ nhớ.
* Điểm cuối duy nhất `POST /graphql` nhận `GraphqlRequest(string? Query)`, kiểm tra 4 nấc trong `ExecuteQuery`, phân giải trường qua `ShapeBook`, trả `{ "data": ..., "errors": null }` khi hợp lệ (`200 OK`) hoặc `{ "data": null, "errors": [...] }` khi lỗi (`400 Bad Request`). Thuộc tính `HasErrors` gắn `[JsonIgnore]` để không rò rỉ vào JSON phản hồi.

### 3. Kết quả chạy thật (`BookGraphql.Client`)
![BookGraphql chạy 2 tiến trình Api và Client](anh/bai1-bookgraphql-client.png)

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "Clean Code" },
    { "id": 4, "title": "The Pragmatic Programmer" },
    { "id": 5, "title": "Domain-Driven Design" }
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
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

### 4. Bảng phá thử `BookGraphql` (Slide 41)

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|:---|:---|:---|:---|
| Truy vấn `{ books { Title } }` | 400 báo trường không hỗ trợ | `400 Bad Request` — `"Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"` | Kiểm tra danh sách trường dùng `StringComparer.Ordinal` nên phân biệt hoa thường (`Title` ≠ `title`). |
| `{ book(id: 3) { title } }` | 400 báo sai cú pháp | `400 Bad Request` — `"Truy van can co dang: query { books { id title } }."` | Bản học tập dùng Regex tìm `books { ... }`, chưa hỗ trợ `book` đơn lẻ và argument `(id: ...)`. |
| Thân `{ "query": "" }` | 400 báo truy vấn rỗng | `400 Bad Request` — `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `ExecuteQuery` chặn ngay chuỗi rỗng hoặc toàn khoảng trắng. |
| `GET /graphql` | 405 Method Not Allowed | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)`, không có `MapGet("/graphql", ...)`. |
| Bỏ header `Content-Type` | 415 Unsupported Media Type | `415 Unsupported Media Type` | Model binding record `GraphqlRequest` của ASP.NET Core yêu cầu `Content-Type: application/json`. |
| Tắt máy chủ rồi chạy máy khách | Báo lỗi kết nối nhưng không sập | `Loi ket noi: No connection could be made...` | Hai tiến trình độc lập; máy khách bắt `HttpRequestException` nên thoát êm, không văng unhandled exception. |

---

## PHẦN II: BÀI 2 — `GraphqlSubmissionSystem` (EduSubmit GraphQL)

### 1. Cấu trúc thư mục
```text
GraphqlSubmissionSystem/
├─ GraphqlSubmissionSystem.slnx
├─ .gitignore
├─ requests.http
└─ src/
   ├─ Submission.GraphqlApi/      (Program.cs, SimpleGraphqlExecutor.cs — cổng 5000)
   └─ Submission.GraphqlClient/   (Program.cs — console client)
```

### 2. Thiết kế — Trả lời 5 câu hỏi thiết kế (Slide 52)
1. **Màn hình cần trường nào?**
   * Màn hình danh sách gọn cho sinh viên: `id`, `title`, `isOpen`.
   * Màn hình bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
   * Màn hình kiểm tra điểm tối đa (BT1): `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   * `Assignment { id: ID!, title: String!, description: String, dueDate: String, isOpen: Boolean!, maxPoints: Int!, submissionCount: Int! }`.
   * Quan hệ: mỗi `Assignment` có danh sách `List<Submission>` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   * Trường gốc `Query.assignments` (không tham số trong bản giáo trình).
   * Giao thức HTTP qua một điểm cuối duy nhất `POST /graphql` (cổng `5000`). Ngoài ra giữ `GET /api/assignments` kiểu REST để đo so sánh kích thước phản hồi.
4. **Resolver lấy dữ liệu từ đâu?**
   * `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc thẳng từ thuộc tính của `record Assignment` trong bộ nhớ.
   * `dueDate`: định dạng `DateOnly` thành chuỗi `yyyy-MM-dd` để khớp kiểu `String` trong lược đồ.
   * `submissionCount`: **trường tính ra** từ `assignment.Submissions.Count` — máy khách không cần tải cả mảng `submissions` về rồi tự đếm.
5. **Lỗi và giới hạn?**
   * Truy vấn rỗng / chỉ có khoảng trắng → `400 Bad Request` với `"Truy van GraphQL khong duoc rong."`.
   * Truy vấn sai định dạng (không khớp `assignments { ... }`) → `400 Bad Request` với `"Truy van can co dang: query { assignments { id title } }."`.
   * Yêu cầu trường không nằm trong `SupportedAssignmentFields` → `400 Bad Request` với `"Truong khong ho tro: ..."`.
   * Hợp lệ → `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

### 3. Giải thích kỹ thuật (Slide 64)
* **Vì sao dùng `Dictionary<string, object?>` ở máy chủ và `JsonElement` ở máy khách?**
  * Ở **máy chủ**, mỗi truy vấn GraphQL có thể hỏi một tập trường khác nhau (lúc 3 trường, lúc 4 trường). Nếu trả về một `record`/`DTO` cố định của C#, bộ tuần tự hóa JSON sẽ luôn xuất ra toàn bộ thuộc tính (hoặc xuất giá trị `null` cho các trường không hỏi), gây **over-fetching**. Dùng `Dictionary<string, object?>` giúp máy chủ chỉ đưa đúng những khóa được hỏi vào từ điển, nên JSON trả về khớp chính xác hình dạng truy vấn.
  * Ở **máy khách**, vì hình dạng JSON trả về thay đổi theo từng câu truy vấn nên không thể dùng một class DTO cố định để deserialize cho mọi truy vấn. `JsonElement?` trong `System.Text.Json` cho phép đọc động dữ liệu JSON trả về theo đúng các trường đã hỏi mà không cần định nghĩa hàng loạt DTO tương ứng từng màn hình.
* **Chọn REST hay GraphQL cho EduSubmit?**
  * EduSubmit kết hợp **cả hai** theo nhu cầu từng màn hình, không bỏ REST:
    * **Giữ REST** cho các thao tác cốt lõi có hợp đồng cố định và cần ngữ nghĩa HTTP rõ ràng / bộ nhớ đệm HTTP: tạo bài tập, nộp bài (`POST /api/assignments/{id}/submissions` → `201 Created` + `Location`), đọc trạng thái một lượt nộp (`GET /api/submissions/{id}`).
    * **Dùng GraphQL** cho các màn hình đọc tổ hợp linh hoạt như danh sách gọn trên di động và bảng điều khiển giảng viên (`id`, `title`, `dueDate`, `submissionCount`), giúp giảm băng thông và tránh phình điểm cuối (`/summary`, `/dashboard`, `/v2/...`).

### 4. Kết quả chạy thật (`Submission.GraphqlClient`)
![EduSubmit GraphQL chạy 2 tiến trình Api và Client](anh/bai2-edusubmit-client.png)

```text
Truy van gon cho danh sach bai tap
----------------------------------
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

Truy van BT1 - co truong maxPoints
----------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 100 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 100 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 100 }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount

So sanh kich thuoc phan hoi cho man hinh danh sach
--------------------------------------------------
REST    GET  /api/assignments : 644 byte (du moi truong)
GraphQL POST /graphql         : 189 byte (id, title, isOpen)
Tiet kiem                     : 70.7%
```

### 5. Bảng phá thử EduSubmit GraphQL (Slide 60)

| Thao tác (`requests.http`) | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|:---|:---|:---|:---|
| `{ assignments { Title } }` | 400 báo trường không hỗ trợ | `400` — `"Truong khong ho tro: Title..."` | `Except(..., StringComparer.Ordinal)` phân biệt chữ hoa/thường. |
| `{ assignments { title submissions { status } } }` | 400 báo sai dạng truy vấn | `400` — `"Truy van can co dang: query { assignments { id title } }."` | Bản tối giản dùng Regex đơn cấp, chưa hỗ trợ truy vấn lồng `{ ... { ... } }`. |
| `{ assignment(id: 1) { title } }` | 400 báo sai dạng truy vấn | `400` — `"Truy van can co dang: query { assignments { id title } }."` | Bản tối giản chưa hỗ trợ trường số ít `assignment` và argument `(id: 1)`. |
| `{ assignments { id id title } }` | 200, trường `id` chỉ xuất hiện 1 lần | `200` — mỗi phần tử chỉ có `id` và `title` | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` loại bỏ trường trùng. |
| `query { banana { id } assignments { id } }` | 200, chỉ trả về `assignments` | `200` — `{ "data": { "assignments": [{"id":1},{"id":2},{"id":3}] }, "errors": null }` | Regex chỉ bắt cụm `assignments { ... }` và bỏ qua `banana { id }` — minh họa hạn chế của Regex so với thư viện parser chuẩn như Hot Chocolate. |
| `POST` thiếu `Content-Type` | 415 Unsupported Media Type | `415 Unsupported Media Type` | ASP.NET Core yêu cầu `Content-Type: application/json` khi bind JSON. |
| `GET /graphql` | 405 Method Not Allowed | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost("/graphql", ...)`. |
| Thân `{"q": "{ assignments { id } }"}` | 400 báo truy vấn rỗng | `400` — `"Truy van GraphQL khong duoc rong."` | Sai tên khóa JSON nên `request.Query` bị `null` → bị chặn ở nấc 1. |

---

## PHẦN III: DANH SÁCH KIỂM TRA ĐIỀU KIỆN NỘP (SLIDE 64)

* [x] **1. Chạy được**: `dotnet build` cả 2 solution (`BookGraphql.slnx`, `GraphqlSubmissionSystem.slnx`) đạt `0 Warning(s), 0 Error(s)`; `/graphql` trả về các hình dạng JSON khác nhau theo truy vấn; trường lạ trả `400`; có BT1 `maxPoints`; máy khách xử lý lỗi mạng & lỗi 400 không sập.
* [x] **2. `requests.http`**: Đầy đủ cho cả 2 bài (`BookGraphql/requests.http` có 9 ca; `GraphqlSubmissionSystem/requests.http` có 11 ca gồm `GET /`, `GET /api/assignments`, 2 truy vấn hợp lệ + `maxPoints`, trường lạ, rỗng, sai hoa thường, thiếu `Content-Type`, `GET /graphql`, sai khóa JSON).
* [x] **3. Giải thích (`README.md`)**: Đầy đủ 5 câu hỏi thiết kế, lý do dùng `Dictionary` và `JsonElement`, và phân tích chọn REST hay GraphQL cho EduSubmit.
* [x] **4. Phá thử**: Bảng 4 cột đầy đủ cho cả `BookGraphql` (6 dòng) và `EduSubmit GraphQL` (8 dòng).
* [x] **5. Git & PR**: Đã có `.gitignore` chặn `bin/`, `obj/` ở cả 2 bài. Khi nộp vào repo lớp, copy thư mục `Bai4` vào `<Họ tên - MSSV>/Bai4`, commit theo bước (không kèm `bin/`, `obj/`) và tạo PR tên `"Bai4 - MSSV - Họ tên"`.
