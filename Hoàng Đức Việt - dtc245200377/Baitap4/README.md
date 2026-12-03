# BÀI THỰC HÀNH 4: REST VÀ GRAPHQL TRONG .NET 10

Báo cáo thực hành xây dựng và đối chiếu API theo kiến trúc **REST** và **GraphQL** (không dùng thư viện GraphQL bên thứ ba) trên nền tảng **.NET 10 SDK** (`ASP.NET Core Minimal API` và `Console App`).

## Cấu trúc thư mục & Cách chạy nhanh

```text
Baitap4/
├── .gitignore
├── README.md
├── requests.http
├── images/
│   ├── 01-bookgraphql-run.png
│   ├── 02-edusubmit-run.png
│   ├── 03-http-tests.png
│   └── 04-git-log.png
├── BookGraphql/                                 # Phần A (cổng 5200)
│   ├── BookGraphql.slnx
│   └── src/
│       ├── BookGraphql.Api/Program.cs
│       └── BookGraphql.Client/Program.cs
└── GraphqlSubmissionSystem/                     # Phần B - EduSubmit (cổng 5000)
    ├── GraphqlSubmissionSystem.slnx
    └── src/
        ├── Submission.GraphqlApi/
        │   ├── Program.cs
        │   └── SimpleGraphqlExecutor.cs
        └── Submission.GraphqlClient/Program.cs
```

Lệnh build và chạy thực tế:

```powershell
# Phần A: BookGraphql (cổng 5200)
dotnet build BookGraphql
dotnet run --project BookGraphql/src/BookGraphql.Api --launch-profile http
dotnet run --project BookGraphql/src/BookGraphql.Client

# Phần B: GraphqlSubmissionSystem (cổng 5000)
dotnet build GraphqlSubmissionSystem
dotnet run --project GraphqlSubmissionSystem/src/Submission.GraphqlApi --launch-profile http
dotnet run --project GraphqlSubmissionSystem/src/Submission.GraphqlClient
```

---

## Mục 1: Thiết kế (5 câu hỏi thiết kế cho EduSubmit GraphQL)

### Câu 1: Hệ thống EduSubmit đang gặp vấn đề gì với REST thuần túy (Over-fetching / Under-fetching), và GraphQL giải quyết bài toán đó ra sao?
- **Vấn đề với REST (`GET /api/assignments`)**: Endpoint REST luôn trả về toàn bộ cấu trúc đối tượng `Assignment` gồm cả `description` dài và danh sách `submissions` chi tiết của tất cả sinh viên.
  - Ở **màn hình danh sách bài tập của sinh viên**, giao diện chỉ cần `id`, `title`, `isOpen`, `maxPoints` — các trường `description`, `dueDate` và mảng `submissions` đều thừa (**Over-fetching**), làm phình payload trên mạng (1057 bytes thay vì 231 bytes).
  - Ở **bảng điều khiển giảng viên**, giao diện cần biết số lượng bài đã nộp (`submissionCount`), nếu REST chỉ trả metadata thì client phải gọi thêm API đếm (**Under-fetching / N+1 requests**), còn nếu nhúng cả mảng `submissions` vào JSON thì client phải tải toàn bộ chi tiết bài nộp chỉ để gọi `.length`.
- **Cách GraphQL giải quyết**: Client gửi truy vấn khai báo chính xác những trường cần lấy trong `POST /graphql` (ví dụ `{ assignments { id title isOpen maxPoints } }` hoặc `{ assignments { id title dueDate submissionCount } }`). Server chỉ lọc và trả về đúng phần dữ liệu được yêu cầu.

### Câu 2: Vì sao EduSubmit chỉ dùng GraphQL cho truy vấn đọc (`Query`) mà không thay thế toàn bộ CRUD REST bằng GraphQL `Mutation`?
- Giao thức REST với các động từ HTTP chuẩn (`GET`, `POST`, `PUT`, `DELETE`) và mã trạng thái rõ ràng (`201 Created`, `400 Bad Request`, `404 Not Found`, `415 Unsupported Media Type`) rất mạnh cho các thao tác ghi dữ liệu (nộp bài, upload file bài làm, chấm điểm) và dễ tích hợp hạ tầng cache/monitoring/webhook.
- GraphQL trong EduSubmit được đặt ở vai trò **Read / Query Aggregation Layer** để tối ưu hóa các màn hình đọc có cấu trúc hiển thị khác nhau theo từng vai trò (Sinh viên vs Giảng viên) mà không phải tạo nhiều endpoint REST dị bản như `/api/assignments/summary` hay `/api/assignments/lecturer-view`.

### Câu 3: Hợp đồng dữ liệu (Schema) cho `Assignment` nên gồm những trường nào, và trường tính toán như `submissionCount` hay trường mở rộng `maxPoints` được thiết kế ra sao?
- Đối tượng `Assignment` trên GraphQL cung cấp 7 trường chuẩn hóa theo quy ước `camelCase`:
  - **Trường dữ liệu gốc**: `id` (`int`), `title` (`string`), `description` (`string`), `dueDate` (`string` chuẩn hóa định dạng ISO `yyyy-MM-dd`), `isOpen` (`bool`), `maxPoints` (`int`, tích hợp theo BT1).
  - **Trường tính toán (Computed Field)**: `submissionCount` (`int`) được tính trực tiếp từ `assignment.Submissions.Count` ở phía server. Điều này giúp giấu cấu trúc mảng `Submissions` nội bộ (bảo vệ quyền riêng tư mã số sinh viên khi hiển thị tổng quan) đồng thời giảm mạnh dung lượng truyền tải.

### Câu 4: Thiết kế kiểm tra hợp lệ (Validation) và phản hồi lỗi ở `POST /graphql` cần tuân theo nguyên tắc nào?
- Sử dụng quy trình kiểm tra nhiều nấc trong `SimpleGraphqlExecutor` (3 nấc) và `BookGraphql.Api` (4 nấc) theo thứ tự từ ngoài vào trong:
  1. **Kiểm tra rỗng**: Từ chối chuỗi `query` rỗng hoặc chỉ chứa khoảng trắng (tránh xử lý Regex vô ích).
  2. **Kiểm tra cú pháp khung truy vấn**: Bắt buộc khớp chính xác mẫu `{ assignments { ... } }` (hoặc `{ books { ... } }`), phân biệt chữ hoa/thường và chặn truy vấn lồng `{ ... { ... } }` vì phiên bản hiện tại chưa hỗ trợ nested selection.
  3. **Kiểm tra danh sách trường hợp lệ**: Đối chiếu từng trường với tập hợp trường được phép (`AllowedFields`, dùng `StringComparer.Ordinal`). Bất kỳ trường lạ (`score`, `price`) hoặc sai hoa/thường (`Title`) đều bị từ chối ngay.
- **Chuẩn phản hồi lỗi**: Mọi lỗi truy vấn hợp lệ về mặt JSON nhưng sai logic/cú pháp GraphQL đều trả về HTTP `400 Bad Request` kèm cấu trúc thống nhất `{ "data": null, "errors": [ { "message": "..." } ] }` giúp client xử lý đồng nhất.

### Câu 5: Khi nghiệp vụ thay đổi (ví dụ BT1 thêm `maxPoints` hoặc mở rộng thêm bộ lọc), thiết kế hiện tại hỗ trợ tiến hóa (Schema Evolution) như thế nào?
- Vì GraphQL không ép cứng một DTO đầu ra cố định mà lọc trường động theo truy vấn của từng client, việc bổ sung trường mới `maxPoints` vào `Assignment` và vào `AllowedFields` / `ShapeAssignment` trong `SimpleGraphqlExecutor` **không phá vỡ bất kỳ client cũ nào** (client cũ không hỏi `maxPoints` vẫn nhận đúng tập trường cũ).
- Hệ thống không cần nâng phiên bản URL kiểu `/api/v2/assignments`; các client mới chỉ cần bổ sung `maxPoints` vào chuỗi query là sử dụng được ngay.

---

## Mục 2: Giải thích kỹ thuật

### 1. Vì sao dùng `Dictionary<string, object?>` ở Server?
- Trong `System.Text.Json`, nếu server trả về một `record` hoặc `class` C# cố định (ví dụ `AssignmentDto`), mọi thuộc tính công khai của lớp đó đều bị serialize ra JSON (kể cả khi gán giá trị `null`), khiến server **không thể loại bỏ hoàn toàn các trường mà client không hỏi**.
- Khi dùng `Dictionary<string, object?>` trong `ShapeBook` và `ShapeAssignment`:
  - Server chỉ `Add`/gán đúng những khóa (`key`) mà client yêu cầu trong truy vấn. Các trường không hỏi hoàn toàn vắng mặt trong JSON kết quả, giúp tiết kiệm tối đa từng byte payload.
  - Giữ nguyên chính xác tên trường `camelCase` (`dueDate`, `isOpen`, `submissionCount`, `maxPoints`) theo hợp đồng GraphQL mà không phụ thuộc vào chính sách đặt tên toàn cục.
  - Dễ dàng ánh xạ linh hoạt cả thuộc tính thật (`assignment.Title`), dữ liệu đã định dạng (`assignment.DueDate.ToString("yyyy-MM-dd")`), lẫn trường tính toán (`assignment.Submissions.Count`) trong cùng một `switch` expression.
- Kết hợp thêm `[JsonIgnore]` cho thuộc tính `HasErrors` và `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` cho `Errors` trên `GraphqlResponse` giúp JSON khi thành công chỉ có `{ "data": { ... } }` và khi lỗi chỉ có `{ "data": null, "errors": [...] }`, đúng chuẩn GraphQL.

### 2. Vì sao dùng `JsonElement` ở Client?
- Phản hồi từ `POST /graphql` có **hình dạng động (Dynamic Shape)** phụ thuộc hoàn toàn vào câu truy vấn gửi lên:
  - Truy vấn 1 trả về `{ id, title, isOpen, maxPoints }`.
  - Truy vấn 2 trả về `{ id, title, dueDate, submissionCount }`.
  - Truy vấn lỗi trả về `{ data: null, errors: [...] }`.
- Nếu client deserialize cứng vào một `record` cố định, nhiều thuộc tính sẽ bị `null`/`default` gây hiểu nhầm giữa "giá trị thật là `false`/`0`" với "trường không được yêu cầu", đồng thời phải tạo nhiều lớp DTO trùng lặp cho từng màn hình.
- `JsonElement` (qua `JsonDocument.Parse`) cho phép client kiểm tra an toàn sự tồn tại của từng khóa bằng `TryGetProperty("data", ...)` hoặc `TryGetProperty("errors", ...)`, và duyệt động toàn bộ các trường thực sự được trả về bằng `EnumerateObject()` mà không cần định nghĩa trước hàng loạt DTO tĩnh.

### 3. Phân tích: Khi nào EduSubmit dùng REST, khi nào dùng GraphQL?

| Tiêu chí | Dùng **REST** trong EduSubmit | Dùng **GraphQL** trong EduSubmit |
| :--- | :--- | :--- |
| **Bản chất thao tác** | Ghi dữ liệu / hành động nghiệp vụ (Command): tạo bài tập, nộp bài (`POST`), upload tệp, cập nhật điểm (`PUT`/`PATCH`), xóa (`DELETE`). | Đọc và tổng hợp dữ liệu (Query): hiển thị danh sách bài tập cho SV, bảng điều khiển thống kê cho GV, tra cứu hồ sơ. |
| **Hình dạng dữ liệu** | Tài nguyên có cấu trúc cố định, hầu hết màn hình đều dùng đủ toàn bộ trường (ví dụ: trang chi tiết một bài tập `GET /api/assignments/{id}`). | Cùng một thực thể nhưng nhiều màn hình/thiết bị (Web SV, Web GV, Mobile) cần tập hợp trường khác nhau. |
| **Yêu cầu băng thông & số request** | Chấp nhận tải đầy đủ tài nguyên hoặc tận dụng HTTP Cache (`ETag`, `Cache-Control`, CDN) cho `GET` URL cố định. | Cần giảm dung lượng mạng tối đa (tránh Over-fetching) và gom dữ liệu tính toán (`submissionCount`) trong 1 lần gọi. |
| **Xử lý lỗi & HTTP semantics** | Cần phân biệt chi tiết mã HTTP (`201`, `400`, `401`, `403`, `404`, `409`) ở tầng gateway/client. | Phản hồi lỗi theo từng truy vấn qua mảng `errors` (`400 Bad Request` trong cài đặt tối giản này). |

---

## Mục 3: Kết quả chạy & So sánh

### 3.1. Kết quả build cả 2 solution (.NET 10 SDK `10.0.403`)

```text
> dotnet build BookGraphql
  BookGraphql.Client -> E:\Code_demo\Bai4\BookGraphql\src\BookGraphql.Client\bin\Debug\net10.0\BookGraphql.Client.dll
  BookGraphql.Api -> E:\Code_demo\Bai4\BookGraphql\src\BookGraphql.Api\bin\Debug\net10.0\BookGraphql.Api.dll
Build succeeded.
    0 Warning(s)
    0 Error(s)

> dotnet build GraphqlSubmissionSystem
  Submission.GraphqlClient -> E:\Code_demo\Bai4\GraphqlSubmissionSystem\src\Submission.GraphqlClient\bin\Debug\net10.0\Submission.GraphqlClient.dll
  Submission.GraphqlApi -> E:\Code_demo\Bai4\GraphqlSubmissionSystem\src\Submission.GraphqlApi\bin\Debug\net10.0\Submission.GraphqlApi.dll
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### 3.2. Kết quả chạy thực tế Phần A: `BookGraphql` (Cổng `5200`)

Kiểm tra `GET http://localhost:5200/`:
```json
{"service":"BookGraphqlApi","graphqlEndpoint":"/graphql"}
```

Output thực tế khi chạy `BookGraphql.Client`:
```text
=== BOOK GRAPHQL CLIENT (http://localhost:5200/graphql) ===
--- 1) Truy van rut gon (id, title) ---
Query: { books { id title } }
HTTP 200 OK | Payload: 233 bytes
  - id=1 | title=Clean Code
  - id=2 | title=Designing Data-Intensive Applications
  - id=3 | title=The Pragmatic Programmer
  - id=4 | title=Domain-Driven Design
  - id=5 | title=Building Microservices

--- 2) Truy van day du 5 truong ---
Query: { books { id title author year genre } }
HTTP 200 OK | Payload: 587 bytes
  - id=1 | title=Clean Code | author=Robert C. Martin | year=2008 | genre=Software Engineering
  - id=2 | title=Designing Data-Intensive Applications | author=Martin Kleppmann | year=2017 | genre=Distributed Systems
  - id=3 | title=The Pragmatic Programmer | author=Andrew Hunt & David Thomas | year=1999 | genre=Software Craftsmanship
  - id=4 | title=Domain-Driven Design | author=Eric Evans | year=2003 | genre=Software Architecture
  - id=5 | title=Building Microservices | author=Sam Newman | year=2021 | genre=Distributed Systems

--- 3) Truy van loi voi truong khong ho tro (price) ---
Query: { books { id title price } }
HTTP 400 BadRequest | Payload: 122 bytes
Phan hoi loi GraphQL (duoc xu ly an toan):
  [Error] Truong khong duoc ho tro: price. Cac truong hop le: id, title, author, year, genre.
```

![Kết quả chạy 3 truy vấn BookGraphql](images/01-bookgraphql-run.png)

### 3.3. Kết quả chạy thực tế Phần B: `GraphqlSubmissionSystem` (Cổng `5000`) & Đo byte REST vs GraphQL

Output thực tế khi chạy `Submission.GraphqlClient`:
```text
=== EDUSUBMIT GRAPHQL CLIENT (http://localhost:5000) ===
--- 1) Man hinh danh sach sinh vien (id, title, isOpen, maxPoints) ---
Query: { assignments { id title isOpen maxPoints } }
HTTP 200 OK | Payload: 231 bytes
  - id=1 | title=Bai tap REST API | isOpen=True | maxPoints=100
  - id=2 | title=Bai tap GraphQL | isOpen=True | maxPoints=100
  - id=3 | title=Bai tap SignalR Realtime | isOpen=False | maxPoints=50

--- 2) Bang dieu khien giang vien (id, title, dueDate, submissionCount) ---
Query: { assignments { id title dueDate submissionCount } }
HTTP 200 OK | Payload: 270 bytes
  - id=1 | title=Bai tap REST API | dueDate=2026-12-10 | submissionCount=3
  - id=2 | title=Bai tap GraphQL | dueDate=2026-12-17 | submissionCount=2
  - id=3 | title=Bai tap SignalR Realtime | dueDate=2026-11-25 | submissionCount=4

--- 3) Truy van loi voi truong khong ho tro (id, score) ---
Query: { assignments { id score } }
HTTP 400 BadRequest | Payload: 159 bytes
Phan hoi loi GraphQL (da bat an toan):
  [Error] Truong khong duoc ho tro: score. Cac truong hop le: id, title, description, dueDate, isOpen, submissionCount, maxPoints.

--- 4) Do kich thuoc payload thuc te: REST vs GraphQL ---
REST (GET /api/assignments - day du tat ca truong): 1057 bytes
GraphQL SV (POST /graphql - truy van gon)        : 231 bytes
GraphQL GV (POST /graphql - bang dieu khien)    : 270 bytes (giam 74,46%)
Chenh lech (REST - GraphQL SV)                    : 826 bytes (giam 78,15%)
```

![Kết quả chạy EduSubmit GraphQL và so sánh byte](images/02-edusubmit-run.png)

#### Bảng tổng hợp so sánh kích thước payload đo thực tế (HTTP Body UTF-8)

| Kịch bản gọi API (`http://localhost:5000`) | HTTP Status | Kích thước thực tế | So với REST (`1057 bytes`) |
| :--- | :---: | :---: | :---: |
| **REST đầy đủ** (`GET /api/assignments`) | `200 OK` | **1057 bytes** | Chuẩn đối chiếu (100%) |
| **GraphQL Sinh viên** (`id, title, isOpen, maxPoints`) | `200 OK` | **231 bytes** | **Giảm 826 bytes (-78.15%)** |
| **GraphQL Giảng viên** (`id, title, dueDate, submissionCount`) | `200 OK` | **270 bytes** | **Giảm 787 bytes (-74.46%)** |
| **GraphQL Đầy đủ 7 trường** (`id, title, description, dueDate, isOpen, submissionCount, maxPoints`) | `200 OK` | **645 bytes** | **Giảm 412 bytes (-38.98%)** *(do không phải tải mảng `submissions`)* |

### 3.4. Kết quả kiểm thử 8 ca chuẩn trong `requests.http`

| STT | Request trong `requests.http` | Kết quả thật | Ghi chú kiểm chứng |
| :---: | :--- | :---: | :--- |
| 1 | `GET /` | `200 OK` (`116 bytes`) | Trả về thông tin service `SubmissionGraphqlApi` |
| 2 | `GET /api/assignments` | `200 OK` (`1057 bytes`) | Trả đủ 3 bài tập và danh sách `submissions` |
| 3 | `POST /graphql` (SV + `maxPoints`) | `200 OK` (`231 bytes`) | Chỉ trả `id, title, isOpen, maxPoints` |
| 4 | `POST /graphql` (GV + `submissionCount`) | `200 OK` (`270 bytes`) | Trả `dueDate` (`yyyy-MM-dd`) và `submissionCount` (3, 2, 4) |
| 5 | `POST /graphql` (trường lạ `score`) | `400 Bad Request` (`159 bytes`) | `{ "data": null, "errors": [{ "message": "Truong khong duoc ho tro: score..." }] }` |
| 6 | `POST /graphql` (truy vấn rỗng `""`) | `400 Bad Request` (`76 bytes`) | `{ "data": null, "errors": [{ "message": "Truy van GraphQL khong duoc de trong." }] }` |
| 7 | `POST /graphql` (sai hoa thường `Title`) | `400 Bad Request` (`159 bytes`) | `{ "data": null, "errors": [{ "message": "Truong khong duoc ho tro: Title..." }] }` |
| 8 | `POST /graphql` (thiếu `Content-Type`) | `415 Unsupported Media Type` | ASP.NET Core từ chối do thiếu `application/json` |

![Kết quả kiểm thử HTTP requests.http](images/03-http-tests.png)

### 3.5. Lịch sử Git (`>= 8` commit qua `git subtree`)

Toàn bộ 10 commit phát triển từng bước của Bài 4 từ `E:\Code_demo\Bai4` đã được nhập nguyên vẹn lịch sử bằng `git subtree add` vào thư mục `Hoàng Đức Việt - dtc245200377/Baitap4`:

![Lịch sử commit Git qua git subtree](images/04-git-log.png)

---

## Mục 4: Bảng phá thử (Thí nghiệm)

Toàn bộ các tình huống phá thử dưới đây đều đã được thực thi trực tiếp trên `Submission.GraphqlApi` (`http://localhost:5000`) và `BookGraphql` (`http://localhost:5200`):

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| **1. Sai hoa thường tên trường**<br>Gửi `POST /graphql` với `{"query": "{ assignments { Title } }"}` | Server từ chối vì `Title` viết hoa chữ đầu không khớp `title`, trả `400 Bad Request`. | **HTTP `400 Bad Request` (159 bytes):**<br>`{"data":null,"errors":[{"message":"Truong khong duoc ho tro: Title. Cac truong hop le: id, title, description, dueDate, isOpen, submissionCount, maxPoints."}]}` | Trong `SimpleGraphqlExecutor`, `AllowedFieldSet` dùng `StringComparer.Ordinal` (phân biệt hoa thường chặt chẽ như đặc tả GraphQL), nên `Title` bị chặn ngay ở nấc kiểm tra trường. |
| **2. Truy vấn lồng chưa hỗ trợ**<br>Gửi `POST /graphql` với `{"query": "{ assignments { id submissions { studentCode } } }"}` | Regex không cho phép dấu `{` lồng nhau nên bị chặn ở bước kiểm tra cú pháp, trả `400 Bad Request`. | **HTTP `400 Bad Request` (143 bytes):**<br>`{"data":null,"errors":[{"message":"Cu phap truy van khong hop le. Hay dung dang: { assignments { id title } } (khong ho tro truy van long)."}]}` | `AssignmentsQueryRegex` sử dụng nhóm ký tự `[^{}]*` bên trong `assignments { ... }`, nên bất kỳ dấu `{` lồng bên trong nào đều khiến Regex không khớp và bị chặn ở nấc 2. |
| **3. Dùng `GET /graphql` thay vì `POST /graphql`**<br>Gửi `GET http://localhost:5000/graphql` | Endpoint chỉ ánh xạ `MapPost("/graphql", ...)`, nên `GET` sẽ bị từ chối với `405 Method Not Allowed`. | **HTTP `405 Method Not Allowed` (`0 bytes`)**, header phản hồi có `Allow: POST`. | Routing của ASP.NET Core Minimal API tìm thấy route `/graphql` nhưng không khớp HTTP method `GET`, nên trả `405` kèm danh sách method hợp lệ (`POST`). |
| **4. Thiếu header `Content-Type`**<br>Gửi `POST /graphql` có body JSON nhưng xóa header `Content-Type` | ASP.NET Core Minimal API không phân tích được thân JSON và trả `415 Unsupported Media Type`. | **HTTP `415 Unsupported Media Type`**, phát sinh `BadHttpRequestException: Expected a supported JSON media type but got "".` | Minimal API yêu cầu header `Content-Type` thuộc nhóm JSON (`application/json`) trước khi deserialize `GraphqlRequest`; nếu thiếu header này, pipeline chặn ở tầng binding và trả `415`. |
| **5. Sai khóa JSON `{"q": "..."}`**<br>Gửi `POST /graphql` (`Content-Type: application/json`) với body `{"q": "{ assignments { id title } }"}` | `System.Text.Json` không ánh xạ được khóa `q` vào thuộc tính `Query`, nên `Query` bị `null` và nấc kiểm tra rỗng trả `400 Bad Request`. | **HTTP `400 Bad Request` (76 bytes):**<br>`{"data":null,"errors":[{"message":"Truy van GraphQL khong duoc de trong."}]}` | Model `GraphqlRequest(string? Query)` chỉ bind khóa JSON `query` (không phân biệt hoa/thường tên property C#). Khóa `q` bị bỏ qua nên `request.Query` là `null`, kích hoạt nấc 1 (`string.IsNullOrWhiteSpace`). |
| **6. Tắt server khi chạy client**<br>Tắt `Submission.GraphqlApi` (và `BookGraphql.Api`), chạy trực tiếp `Submission.GraphqlClient` (và `BookGraphql.Client`) | `HttpClient` ném `HttpRequestException` (từ chối kết nối TCP), nhưng nhờ khối `try/catch`, client không bị crash mà in thông báo lỗi rõ ràng. | Client kết thúc sạch (`exit code 0`) và in:<br>`[Connection Error] Khong ket noi duoc toi server: No connection could be made because the target machine actively refused it. (localhost:5000)` *(và tương tự `localhost:5200` với BookGraphql)*. | Trong hệ thống phân tán, client luôn phải giả định server có thể ngừng hoạt động hoặc mất mạng; bắt `HttpRequestException` giúp ứng dụng suy giảm duyên dáng (graceful degradation) thay vì văng ngoại lệ chưa xử lý. |
| **7. Truy vấn chứa trường không tồn tại (`score` / `price`)**<br>Gửi `{ assignments { id score } }` và `{ books { id title price } }` | Server phát hiện trường không nằm trong schema và trả `400 Bad Request`; client đọc mảng `errors` bằng `JsonElement`. | **HTTP `400 Bad Request`**:<br>- EduSubmit: `Truong khong duoc ho tro: score...`<br>- BookGraphql: `Truong khong duoc ho tro: price...` | Nhờ cơ chế kiểm tra danh sách trường trước khi thực thi `ShapeAssignment` / `ShapeBook`, lỗi được phát hiện sớm và trả đúng cấu trúc `{ data: null, errors: [...] }`. |
| **8. Truy vấn rỗng `{"query": ""}`**<br>Gửi chuỗi truy vấn rỗng lên `POST /graphql` | Nấc kiểm tra đầu tiên bắt chuỗi rỗng trước khi chạy Regex, trả `400 Bad Request`. | **HTTP `400 Bad Request` (76 bytes):**<br>`{"data":null,"errors":[{"message":"Truy van GraphQL khong duoc de trong."}]}` | Kiểm tra `string.IsNullOrWhiteSpace(query)` ngay đầu `Execute` / `ExecuteQuery` giúp tiết kiệm CPU vì không phải biên dịch/đối khớp Regex với dữ liệu đầu vào rỗng. |
