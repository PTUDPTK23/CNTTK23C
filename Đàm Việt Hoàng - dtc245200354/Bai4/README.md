# Bài 4 – Các kiểu API phía máy khách: REST và GraphQL

## 1. Giới thiệu bài tập

Bài thực hành số 4 thuộc học phần **Phát triển ứng dụng phân tán**, triển khai và kiểm chứng mô hình **GraphQL** bằng **C# / .NET 10 / ASP.NET Core Minimal API** không dùng thư viện ngoài, qua hai hệ thống:

1. **`BookGraphql`** (Phần 1–2, Slide 31–49): Máy chủ và máy khách GraphQL tối giản quản lý danh sách 5 đầu sách, tự cài đặt các bước phân tích trường bằng Regex, kiểm tra lược đồ, bộ phân giải động `ShapeBook` và xử lý phản hồi `data` / `errors`.
2. **`GraphqlSubmissionSystem`** (Phần 2–3 & Bài tập cuối chương, Slide 42–64): Hệ thống quản lý bài tập và lượt nộp **EduSubmit** hỗ trợ:
   - Bộ thực thi Regex cơ bản (`SimpleGraphqlExecutor` tại `/graphql/simple`).
   - Bộ phân tích cú pháp đệ quy (`GraphqlParser`) và lược đồ `EduSchema` tại `/graphql` hỗ trợ truy vấn lồng (BT2), `maxPoints` (BT1), `Argument`, `Variable`, `Alias`, `Mutation` (`submitAssignment`), kiểm tra lỗi cú pháp/lược đồ/nghiệp vụ.
   - Điểm cuối REST đối chiếu `GET /api/assignments` để đo kích thước payload và hiệu năng 10 lần gọi (BT3).
   - Lược đồ SDL bảng điều khiển giảng viên (BT4).

---

## 2. Mục tiêu

- Hiểu rõ 3 hạn chế của REST (**over-fetching**, **under-fetching**, **phình điểm cuối**) và cách GraphQL giải quyết bằng một điểm cuối duy nhất `POST /graphql`.
- Nắm vững cơ chế hoạt động bên trong một máy chủ GraphQL: **Lược đồ (Schema/SDL) → Phân tích cú pháp (Parse) → Kiểm tra hợp đồng (Validate) → Bộ phân giải (Resolver) → Trả về `{ data, errors }`**.
- Biết viết máy khách dùng `HttpClient`, `PostAsJsonAsync` và đọc JSON động bằng `JsonElement`, xử lý đầy đủ lỗi mạng, lỗi HTTP (400/405/415), lỗi cú pháp, lỗi lược đồ, lỗi nghiệp vụ và trường hợp không tìm thấy (`null`).
- Đo đạc thực tế kích thước dữ liệu và thời gian thực thi giữa REST và GraphQL trên cùng tập dữ liệu EduSubmit.

---

## 3. Công nghệ sử dụng

- **.NET SDK**: `.NET 10` (`net10.0`, đã kiểm tra chạy thực tế trên `10.0.403`)
- **ASP.NET Core Minimal API**: `MapGet`, `MapPost`
- **System.Text.Json**: `JsonElement`, `[JsonIgnore]`, `Dictionary<string, object?>`
- **System.Text.RegularExpressions**: `Regex` cho `ParseBookFields` và `ParseAssignmentFields`
- **System.Net.Http.Json**: `HttpClient`, `PostAsJsonAsync`, `ReadFromJsonAsync`
- **REST Client (`.http`)**: `BookGraphql/requests.http` và `GraphqlSubmissionSystem/requests.http`

---

## 4. Cấu trúc thư mục

```text
Bai4/
├── .gitignore
├── README.md
├── BookGraphql/
│   ├── .gitignore
│   ├── BookGraphql.slnx
│   ├── requests.http
│   ├── schema.graphql
│   └── src/
│       ├── BookGraphql.Api/
│       │   ├── BookGraphql.Api.csproj
│       │   ├── Program.cs
│       │   └── Properties/launchSettings.json
│       └── BookGraphql.Client/
│           ├── BookGraphql.Client.csproj
│           └── Program.cs
└── GraphqlSubmissionSystem/
    ├── .gitignore
    ├── GraphqlSubmissionSystem.slnx
    ├── dashboard-schema.graphql
    ├── requests.http
    └── src/
        ├── Submission.GraphqlApi/
        │   ├── Submission.GraphqlApi.csproj
        │   ├── Program.cs
        │   ├── SimpleGraphqlExecutor.cs
        │   ├── GraphqlParser.cs
        │   ├── EduSchema.cs
        │   └── Properties/launchSettings.json
        └── Submission.GraphqlClient/
            ├── Submission.GraphqlClient.csproj
            └── Program.cs
```

---

## 5. Hướng dẫn cài đặt và chạy API

### A. Chạy `BookGraphql.Api` (cổng `5200`)

Mở Terminal 1 tại thư mục `Bai4/BookGraphql`:

```powershell
dotnet build BookGraphql.slnx
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
```

### B. Chạy `Submission.GraphqlApi` (cổng `5000`)

Mở Terminal 1 tại thư mục `Bai4/GraphqlSubmissionSystem`:

```powershell
dotnet build GraphqlSubmissionSystem.slnx
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

> Lưu ý: Tắt máy chủ Bài 2/Bài 3 nếu đang chiếm cổng `5000`.

---

## 6. Hướng dẫn chạy Client

### A. Chạy `BookGraphql.Client`

Mở Terminal 2 tại thư mục `Bai4/BookGraphql` (trong khi `BookGraphql.Api` đang chạy):

```powershell
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

### B. Chạy `Submission.GraphqlClient`

Mở Terminal 2 tại thư mục `Bai4/GraphqlSubmissionSystem` (trong khi `Submission.GraphqlApi` đang chạy):

```powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

---

## 7. Danh sách endpoint

### BookGraphql (`http://localhost:5200`)

| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| `GET` | `/` | Trả thông tin dịch vụ `{ service: "BookGraphqlApi", graphqlEndpoint: "/graphql" }` |
| `POST` | `/graphql` | Nhận `{ "query": "..." }`, thực thi và trả `200 OK` hoặc `400 Bad Request` |

### GraphqlSubmissionSystem (`http://localhost:5000`)

| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| `GET` | `/` | Trả thông tin dịch vụ và danh sách endpoint |
| `GET` | `/graphql/schema` | Trả về lược đồ SDL đầy đủ của EduSubmit |
| `GET` | `/api/assignments` | Điểm cuối REST trả đầy đủ mọi trường của bài tập (dùng đối chiếu kích thước & tốc độ) |
| `POST` | `/graphql` | Điểm cuối GraphQL chính (`EduSchema` + `GraphqlParser` đệ quy: BT1, BT2, Argument, Variable, Alias, Mutation) |
| `POST` | `/graphql/simple` | Điểm cuối giữ lại `SimpleGraphqlExecutor` dùng Regex để đối chiếu với bản cơ bản (Slide 56–60) |

---

## 8. Giải thích kiến trúc GraphQL

### Đường đi 5 bước của một truy vấn GraphQL

1. **Nhận (`POST /graphql`)**: Máy chủ nhận thân JSON `{ "query": "...", "variables": { ... } }` thông qua model binding vào `GraphqlRequest`.
2. **Phân tích cú pháp (Parse)**: Chuyển chuỗi văn bản truy vấn thành danh sách trường (`ParseBookFields` / `ParseAssignmentFields` bằng Regex) hoặc cây `GraphqlDocument` / `GraphqlField` (bằng bộ phân tích đệ quy `GraphqlParser`).
3. **Kiểm tra lược đồ (Validate)**: Đối chiếu các trường, tham số và biến được yêu cầu với lược đồ (`SupportedFields` / `EduSchema`). Nếu có trường lạ (như `price`, `score`, `Title`), từ chối ngay ở bước này (`400 Bad Request`) trước khi chạm vào dữ liệu.
4. **Thực thi bộ phân giải (Execute / Resolver)**: Gọi hàm định hình (`ShapeBook`, `ShapeAssignment`) hoặc resolver con (`submissions`) cho đúng các trường được yêu cầu, tính toán trường dẫn xuất (`submissionCount`).
5. **Trả về (`{ data, errors }`)**: Thành công trả `200 OK` kèm `data`; lỗi cú pháp/lược đồ/nghiệp vụ trả `400 Bad Request` kèm `errors`.

### Vì sao sử dụng `Dictionary<string, object?>` để tạo JSON động?

Nếu máy chủ trả về record cố định như `Book` hay `Assignment`, `System.Text.Json` sẽ tuần tự hóa **tất cả** thuộc tính của record (khiến các trường không được hỏi bị xuất hiện thành `null` hoặc giá trị mặc định, vẫn gây over-fetching). Khi dùng `Dictionary<string, object?>` trong `ShapeBook` và `ShapeAssignment`, chỉ những khóa nằm trong danh sách trường máy khách yêu cầu mới được đưa vào từ điển. Nhờ vậy JSON trả về chỉ chứa đúng các khóa được hỏi, khớp hoàn toàn hình dạng truy vấn.

### Vì sao Client sử dụng `JsonElement` thay vì DTO cố định?

Trong GraphQL, mỗi màn hình gửi một truy vấn có hình dạng khác nhau trên cùng URL `/graphql` (lúc chỉ có `id`, `title`; lúc có `dueDate`, `submissionCount`, hoặc `dangMo`/`daDong` theo alias). Nếu phía Client ép ánh xạ vào một class DTO cố định, các thuộc tính không được hỏi sẽ bị thiếu hoặc dư thừa, buộc phải tạo nhiều class DTO cho mỗi truy vấn. Dùng `JsonElement? Data` giúp Client đọc linh hoạt bất kỳ hình dạng JSON nào mà truy vấn yêu cầu mà không cần định nghĩa nhiều DTO.

### Phân biệt xử lý lỗi phía Client

1. **Lỗi mạng (`HttpRequestException`)**: Máy chủ tắt hoặc sai cổng — bắt `HttpRequestException` để không làm sập chương trình.
2. **Lỗi HTTP (`400`, `405`, `415`)**: Sai phương thức (`GET /graphql` → 405), thiếu `Content-Type: application/json` (→ 415), hoặc lỗi truy vấn (→ 400).
3. **Lỗi cú pháp**: Truy vấn thiếu dấu `}` hoặc chuỗi không đóng ngoặc kép → `400` với thông điệp `"Loi cu phap: ..."`.
4. **Lỗi kiểm tra lược đồ**: Yêu cầu trường không tồn tại (`price`, `score`, `Title`) → `400`.
5. **Lỗi nghiệp vụ**: Mutation `submitAssignment` vào bài đã đóng (`id = 3`) hoặc bài không tồn tại (`id = 99`) → `400`.
6. **Không tìm thấy dữ liệu**: Truy vấn `assignment(id: 99)` trả về `200 OK` với `data.assignment = null` (không phải lỗi HTTP).

---

## 9. Năm câu hỏi thiết kế (Slide 52)

1. **Màn hình cần trường nào?**
   - Danh sách sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount` (và mở rộng `maxPoints`, `submissions { studentCode status }`).
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount, submissions }`.
   - Quan hệ `1-N`: một `Assignment` có nhiều `Submission { studentCode, status }`.
3. **Điểm vào ở đâu?**
   - `Query.assignments(isOpen: Boolean)` và `Query.assignment(id: ID!)` tại `POST /graphql`.
   - `Mutation.submitAssignment(assignmentId: ID!, studentCode: String!)` tại `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc trực tiếp thuộc tính của `Assignment`.
   - `dueDate`: chuyển `DateOnly` sang chuỗi định dạng `"yyyy-MM-dd"`.
   - `submissionCount`: trường tính toán bằng `assignment.Submissions.Count`.
   - `submissions`: lọc theo `status` (nếu có) và gọi resolver con `ShapeSubmission`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai cú pháp, trường không có trong lược đồ, hoặc lỗi nghiệp vụ khi nộp bài → `400 Bad Request` kèm mảng `errors`.
   - Truy vấn hợp lệ → `200 OK` kèm `data` (trường hợp `assignment(id: 99)` không tồn tại trả `200 OK` với `data.assignment = null`).

---

## 10. Kết quả chạy thực tế

### A. Kết quả chạy `BookGraphql` (`http://localhost:5200`)

```text
=== GET / ===
{"service":"BookGraphqlApi","graphqlEndpoint":"/graphql"}

Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    {
      "id": 1,
      "title": "C# in Depth"
    },
    {
      "id": 2,
      "title": "Designing Data-Intensive Applications"
    },
    {
      "id": 3,
      "title": "Clean Architecture"
    },
    {
      "id": 4,
      "title": "ASP.NET Core in Action"
    },
    {
      "id": 5,
      "title": "Learning GraphQL"
    }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    {
      "id": 1,
      "title": "C# in Depth",
      "author": "Jon Skeet",
      "year": 2019,
      "genre": "Programming"
    },
    ... (5 cuon)
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

### B. Kết quả chạy `GraphqlSubmissionSystem` (`http://localhost:5000`)

```text
1. Truy van gon cho danh sach sinh vien (id, title, isOpen)
-----------------------------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "isOpen": true },
    { "id": 2, "title": "Bai tap SignalR", "isOpen": true },
    { "id": 3, "title": "Bai tap GraphQL", "isOpen": false }
  ]
}

2. Truy van cho bang dieu khien giang vien
------------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "dueDate": "2026-03-15", "submissionCount": 2 },
    { "id": 2, "title": "Bai tap SignalR", "dueDate": "2026-03-22", "submissionCount": 1 },
    { "id": 3, "title": "Bai tap GraphQL", "dueDate": "2026-03-29", "submissionCount": 0 }
  ]
}

3. Truy van loi - truong khong ho tro (score)
---------------------------------------------
Loi 400: Truong khong ho tro: score. Truong 'score' khong co trong kieu Assignment.
```

---

## 11. So sánh REST và GraphQL

### Đo kích thước phản hồi thực tế (trên cùng bộ dữ liệu EduSubmit)

- **Giai đoạn trước BT1 (6 trường gốc, không có `maxPoints`)**:
  - `REST GET /api/assignments`: **597 byte** (trả đủ mọi trường gồm `description`, `dueDate`, `submissions`).
  - `GraphQL POST /graphql` (`id, title, isOpen`): **189 byte**.
  - Tiết kiệm: **408 byte (68,3%)**.
- **Giai đoạn sau BT1 (thêm `maxPoints` vào `Assignment`)**:
  - `REST GET /api/assignments`: **686 byte** (tự động phình thêm khi model thêm thuộc tính mới).
  - `GraphQL POST /graphql` (`id, title, isOpen`): **vẫn giữ nguyên 189 byte** (tiết kiệm **497 byte – 72,4%**).

### Nên sử dụng REST hay GraphQL cho EduSubmit và vì sao?

**Nên kết hợp cả hai (Hybrid)** dựa trên nhu cầu từng màn hình:
- **Giữ REST** cho các thao tác CRUD/tài nguyên cốt lõi (tạo bài tập, nộp tệp bài làm multipart, đọc trạng thái một lượt nộp cụ thể): hợp đồng đơn giản, tận dụng mã trạng thái HTTP (`201 Created`, `404 Not Found`) và bộ nhớ đệm HTTP (ETag, `Cache-Control`, CDN).
- **Dùng GraphQL** cho **bảng điều khiển giảng viên** và **ứng dụng di động sinh viên**: mỗi màn hình cần tổ hợp trường khác nhau (`id, title, isOpen` vs `id, title, dueDate, submissionCount, submissions`), cần gom dữ liệu lồng nhau trong một lượt đi–về (giảm under-fetching) và giảm tối đa dung lượng truyền tải trên mạng di động (giảm over-fetching).

---

## 12. Bảng kiểm thử phá thử

### A. Kiểm thử phá thử `BookGraphql`

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Truy vấn `{ books { Title } }` | Lỗi 400 vì sai chữ hoa | `400` `"Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"` | Danh sách `supportedFields` dùng `StringComparer.Ordinal` phân biệt hoa thường |
| Truy vấn `{ book(id: 3) { title } }` | Lỗi 400 do chưa hỗ trợ argument | `400` `"Truy van can co dang: query { books { id title } }."` | `ParseBookFields` chỉ khớp mẫu `books { ... }`, chưa hỗ trợ `book(...)` |
| Gửi thân `{ "query": "" }` | Lỗi 400 truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Nấc 1 trong `ExecuteQuery` chặn `string.IsNullOrWhiteSpace(query)` |
| Gửi `GET /graphql` | Lỗi 405 sai phương thức | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)` |
| Bỏ header `Content-Type: application/json` | Lỗi 415 | `415 Unsupported Media Type` | Minimal API model binding yêu cầu `application/json` |
| Tắt server rồi chạy `BookGraphql.Client` | Client báo lỗi kết nối không bị sập | `HttpRequestException: No connection could be made... (localhost:5200)` | Hai tiến trình độc lập; `try/catch (HttpRequestException)` bắt lỗi mạng an toàn |

### B. Kiểm thử phá thử `EduSubmit GraphQL` (`SimpleGraphqlExecutor` tại `/graphql/simple` và `/graphql`)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | Lỗi 400 phân biệt hoa thường | `400` `"Truong khong ho tro: Title..."` | Kiểm tra tên trường dùng `StringComparer.Ordinal` |
| `{ assignments { title submissions { status } } }` tại `/graphql/simple` | Lỗi 400 do Regex không hiểu ngoặc lồng | `400` `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ đọc một cặp `{ ... }`; tại `/graphql` (BT2 đệ quy) trả `200` đầy đủ |
| `{ assignment(id: 1) { title } }` tại `/graphql/simple` | Lỗi 400 do bản đơn giản chưa có argument | `400` `"Truy van can co dang: query { assignments { id title } }."` | Tại `/graphql` có `EduSchema` trả `200` đúng bài tập số 1 |
| `{ assignments { id id title } }` | Thành công 200, `id` chỉ xuất hiện 1 lần | `200`, mỗi phần tử chỉ có `"id"` và `"title"` | `Distinct(StringComparer.Ordinal)` loại bỏ trường trùng |
| `query { banana { id } assignments { id } }` tại `/graphql/simple` | Có thể bỏ qua `banana` do Regex tìm `assignments` | `200`, bỏ qua `banana` (tại `/graphql` trả `400` `"Truong 'banana' khong co trong kieu Query."`) | Điểm yếu của Regex so với parser đệ quy kiểm tra toàn bộ cây cú pháp |
| `POST /graphql` thiếu `Content-Type` | Lỗi 415 | `415 Unsupported Media Type` | Model binding JSON yêu cầu `Content-Type: application/json` |
| `GET /graphql?query=...` | Lỗi 405 | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost` |
| Gửi thân `{"q": "{ assignments { id } }"}` | Lỗi 400 truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Sai tên khóa JSON nên thuộc tính `GraphqlRequest.Query` bị `null` |

---

## 13. Kết quả bài tập BT1 – BT4

### BT1 – Thêm trường `maxPoints`

- Đã bổ sung `int MaxPoints` vào record `Assignment`, dữ liệu mẫu (`10`, `15`, `20`), `SupportedAssignmentFields`, `ShapeAssignment` và `EduSchema`.
- Kết quả chạy thực tế truy vấn `{ assignments { id title maxPoints } }`:
  - `id: 1, title: "Bai tap REST API", maxPoints: 10`
  - `id: 2, title: "Bai tap SignalR", maxPoints: 15`
  - `id: 3, title: "Bai tap GraphQL", maxPoints: 20`

### BT2 – Truy vấn lồng bằng parser đệ quy (`GraphqlParser.cs` + `EduSchema.cs`)

- Cài đặt bộ tách từ (tokenizer) và parser đệ quy `ParseSelectionSet()` / `ParseField()` xây dựng cây `GraphqlField` hỗ trợ vô hạn cấp lồng, `Argument`, `Variable`, `Alias` và `Mutation`.
- Kết quả chạy truy vấn lồng `assignments { id title submissions { studentCode status } }`:

```json
{
  "assignments": [
    {
      "id": 1,
      "title": "Bai tap REST API",
      "submissions": [
        { "studentCode": "SV001", "status": "received" },
        { "studentCode": "SV002", "status": "graded" }
      ]
    },
    {
      "id": 2,
      "title": "Bai tap SignalR",
      "submissions": [
        { "studentCode": "SV001", "status": "processing" }
      ]
    },
    {
      "id": 3,
      "title": "Bai tap GraphQL",
      "submissions": []
    }
  ]
}
```

- Đã kiểm chứng thêm Phần 2 nâng cao:
  - **Variable**: `query ChiTiet($id: ID!)` với `id = 2` trả về chi tiết bài 2; với `id = 99` trả `200 OK` và `"assignment": null`.
  - **Alias**: `dangMo` (2 bài mở) và `daDong` (1 bài đóng) nằm cùng trong một phản hồi `data`.
  - **Mutation**: `submitAssignment(assignmentId: 2, studentCode: "SV003")` trả `200` `{ "studentCode": "SV003", "status": "received" }` và tăng `submissionCount` của bài 2 lên `2`; nộp vào bài 3 đã đóng trả `400` `"Bai tap 3 da dong, khong nhan bai nop."`.

### BT3 – Đo hiệu năng 10 lần gọi (`id, title`)

Kết quả đo thực tế trên cùng máy (`localhost:5000`, sau 1 lượt warm-up):

| Phương thức (10 lần gọi `id, title`) | Tổng kích thước | Thời gian thực thi |
|---|---:|---:|
| `REST GET /api/assignments` | **6.860 byte** | **3,21 ms** |
| `GraphQL POST /graphql` | **1.460 byte** | **4,39 ms** |
| **Chênh lệch** | **GraphQL nhẹ hơn 4,70 lần (giảm 5.400 byte)** | **Chênh 1,18 ms** |

**Nhận xét nguyên nhân**:
- **Kích thước byte**: GraphQL chỉ trả `id` và `title` nên nhỏ hơn **4,70 lần** so với REST (REST phải gửi toàn bộ `description`, `dueDate`, `isOpen`, `maxPoints` và mảng `submissions`).
- **Thời gian thực thi**: Trên `localhost` không có độ trễ mạng, GraphQL nhỉnh hơn ~1,18 ms do chi phí phân tích cú pháp truy vấn (`GraphqlParser`), kiểm tra lược đồ và tạo `Dictionary` động. Trong môi trường mạng di động/băng thông thấp thực tế, việc giảm 78,7% dung lượng truyền tải sẽ giúp tổng thời gian phản hồi nhanh hơn đáng kể.

### BT4 – Thiết kế SDL bảng điều khiển giảng viên

Lưu tại [dashboard-schema.graphql](GraphqlSubmissionSystem/dashboard-schema.graphql):

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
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

---

## 14. Ảnh chụp màn hình minh chứng

> Tất cả kết quả chạy thực tế giữa hai tiến trình `Api` và `Client` đã được chạy kiểm tra và ghi lại ở Mục 10 và Mục 13. Nếu cần đính kèm ảnh chụp màn hình GUI (PNG) để nộp bài:
>
> 1. Chụp màn hình Terminal chạy `BookGraphql.Api` (cổng `5200`) và `BookGraphql.Client`, lưu vào `docs/bookgraphql-run.png` và chèn: `![BookGraphql Run](docs/bookgraphql-run.png)`.
> 2. Chụp màn hình Terminal chạy `Submission.GraphqlApi` (cổng `5000`) và `Submission.GraphqlClient` (hiển thị 3 truy vấn và dòng so sánh byte), lưu vào `docs/edusubmit-run.png` và chèn: `![EduSubmit GraphQL Run](docs/edusubmit-run.png)`.
