# GraphqlSubmissionSystem – Hệ thống EduSubmit GraphQL (Bài 4)

- **Sinh viên thực hiện:** Lâm Tiến Khôi
- **MSSV:** DTC245200210
- **Môn học:** Phát triển ứng dụng phân tán — Bài 4: REST và GraphQL
- **Địa chỉ máy chủ:** `http://localhost:5000`
- **Điểm cuối GraphQL:** `POST http://localhost:5000/graphql`
- **Điểm cuối REST đối chiếu:** `GET http://localhost:5000/api/assignments`

---

## 1. Giới thiệu

**GraphqlSubmissionSystem** là hệ thống mô phỏng **EduSubmit GraphQL** phục vụ bài thực hành Bài 4. Hệ thống minh họa cách một điểm cuối GraphQL duy nhất (`POST /graphql`) cho phép nhiều màn hình khác nhau (màn hình sinh viên gọn nhẹ và bảng điều khiển giảng viên) tự chọn chính xác các trường dữ liệu cần lấy, đồng thời giữ lại REST API (`GET /api/assignments`) để so sánh trực tiếp dung lượng phản hồi (byte) và giải quyết bài toán *over-fetching*.

**Công nghệ sử dụng:**
- Ngôn ngữ: C# (.NET 10 SDK)
- Máy chủ: ASP.NET Core Minimal API (`MapGet`, `MapPost`)
- Bộ thực thi GraphQL học tập: `SimpleGraphqlExecutor` tự viết bằng `Regex`, `StringComparer.Ordinal` và `Dictionary<string, object?>` (không dùng thư viện GraphQL ngoài, không cần Internet khi chạy)
- Tuần tự hóa JSON: `System.Text.Json` và `JsonElement`
- Máy khách: C# Console Application dùng `HttpClient` (`PostAsJsonAsync`, `ReadFromJsonAsync`, `ReadAsByteArrayAsync`) và raw string literal (`"""..."""`)
- Lưu trữ dữ liệu: `List<Assignment>` trong bộ nhớ (không sử dụng CSDL)

---

## 2. Cấu trúc dự án

```text
GraphqlSubmissionSystem/
│
├── GraphqlSubmissionSystem.sln         # File solution quản lý cả 2 project API và Client
├── README.md                           # Tài liệu giải thích, thiết kế, kết quả chạy và bảng phá thử
├── requests.http                       # Bộ 11 ca kiểm thử HTTP chạy trực tiếp trong VS Code REST Client
├── .gitignore                          # Loại trừ bin/, obj/ và các file tạm của IDE khỏi Git
│
└── src/
    ├── Submission.GraphqlApi/          # Máy chủ ASP.NET Core (cổng 5000)
    │   ├── Program.cs                  # Cấu hình middleware bắt lỗi JSON/Content-Type, dữ liệu mẫu, MapGet("/", "/api/assignments"), MapPost("/graphql")
    │   ├── SimpleGraphqlExecutor.cs    # Phân tích truy vấn, kiểm tra lược đồ thu nhỏ (Ordinal) và định hình dữ liệu (ShapeAssignment)
    │   ├── Models/
    │   │   ├── Assignment.cs           # Record Assignment (Id, Title, Description, DueDate, IsOpen, MaxPoints, Submissions)
    │   │   └── Submission.cs           # Record Submission (StudentCode, Status)
    │   └── DTOs/
    │       └── GraphqlDtos.cs          # GraphqlRequest và GraphqlResponse (Data, Errors, HasErrors có [JsonIgnore])
    │
    └── Submission.GraphqlClient/         # Máy khách Console Application
        ├── Program.cs                  # Menu tương tác 5 chức năng: truy vấn SV, GV, lỗi, đo byte REST vs GraphQL, chạy toàn bộ kiểm thử
        └── DTOs/
            └── GraphqlClientDtos.cs    # GraphqlRequest và GraphqlResponse (dùng JsonElement? Data để đọc động)
```

---

## 3. Hướng dẫn cài đặt

1. Kiểm tra phiên bản .NET SDK (yêu cầu .NET 10):
   ```powershell
   dotnet --version
   ```
2. Di chuyển vào thư mục gốc của dự án `GraphqlSubmissionSystem`:
   ```powershell
   cd "Lam Tien Khoi - DTC245200210/Bai4/GraphqlSubmissionSystem"
   ```
3. Khôi phục gói và biên dịch toàn bộ solution:
   ```powershell
   dotnet restore
   dotnet build
   ```

---

## 4. Hướng dẫn chạy chương trình

Mở 2 cửa sổ Terminal tại thư mục `GraphqlSubmissionSystem`:

**Terminal 1 – Khởi chạy máy chủ API (cổng 5000):**
```powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

**Terminal 2 – Khởi chạy máy khách Console:**
```powershell
dotnet run --project src/Submission.GraphqlClient
```

> Lưu ý: Nếu có dịch vụ khác (ví dụ Bài 3 hoặc OrderBoard) đang giữ cổng `5000`, hãy tắt tiến trình đó trước khi khởi chạy `Submission.GraphqlApi`.

---

## 5. Năm câu hỏi thiết kế (theo trang 52 tài liệu)

### Câu 1: Màn hình cần những trường nào?
- **Màn hình danh sách bài tập cho sinh viên:** chỉ cần `id`, `title`, `isOpen` để hiển thị ngắn gọn tên bài tập và trạng thái đang mở/đã đóng.
- **Màn hình bảng điều khiển giảng viên:** cần `id`, `title`, `dueDate`, `submissionCount`, `maxPoints` (trường bổ sung theo BT1) để theo dõi hạn nộp, tổng số lượt nộp và thang điểm tối đa của từng bài.

### Câu 2: Kiểu dữ liệu và quan hệ giữa `Assignment` và `Submission` là gì?
- `Assignment` gồm: `Id` (`int`), `Title` (`string`), `Description` (`string`), `DueDate` (`DateOnly`), `IsOpen` (`bool`), `MaxPoints` (`int`), `Submissions` (`List<Submission>`).
- `Submission` gồm: `StudentCode` (`string`), `Status` (`string`).
- **Quan hệ:** Một `Assignment` có nhiều `Submission` (quan hệ 1-nhiều lồng trong `List<Submission>`). Ở lược đồ GraphQL tối giản của Bài 4, danh sách `Submissions` được tổng hợp thành trường tính ra `submissionCount` cho bảng điều khiển giảng viên.

### Câu 3: Điểm vào GraphQL ở đâu?
- Toàn bộ truy vấn GraphQL đi qua **một điểm vào HTTP duy nhất**: `POST /graphql` (ánh xạ bằng `app.MapPost("/graphql", ...)`).
- Trường gốc trong lược đồ là `Query.assignments` (không tham số trong bản tối giản), nhận thân JSON có dạng `{ "query": "..." }`.

### Câu 4: Resolver lấy dữ liệu từ đâu?
- Dữ liệu gốc lấy từ danh sách `List<Assignment>` lưu trong bộ nhớ của tiến trình API.
- Hàm `ShapeAssignment(assignment, requestedFields)` đóng vai trò resolver mức đối tượng:
  - Các trường đọc thẳng từ thuộc tính: `id`, `title`, `description`, `isOpen`, `maxPoints`.
  - Trường định dạng: `dueDate` chuyển từ `DateOnly` sang chuỗi `"yyyy-MM-dd"`.
  - Trường tính ra: `submissionCount` được tính bằng `assignment.Submissions.Count` (máy chủ tự đếm, máy khách không phải tải cả mảng `Submissions`).

### Câu 5: Xử lý lỗi và giới hạn truy vấn như thế nào?
- **Kiểm tra nhiều nấc trước khi chạm dữ liệu:**
  1. Truy vấn `null`, rỗng hoặc chỉ có khoảng trắng → trả HTTP `400` với `"Truy van GraphQL khong duoc rong."`.
  2. Sai cấu trúc `query { assignments { ... } }` (ví dụ truy vấn lồng, thiếu ngoặc, có argument chưa hỗ trợ) → trả HTTP `400` với `"Truy van can co dang: query { assignments { id title } }."`.
  3. Trường không nằm trong `SupportedAssignmentFields` hoặc sai chữ hoa/chữ thường (`StringComparer.Ordinal`, ví dụ `Title`, `score`) → trả HTTP `400` với `"Truong khong ho tro: <tên trường>..."`.
  4. JSON sai định dạng → trả HTTP `400` (`"Du lieu JSON khong hop le."`); thiếu/sai `Content-Type` → trả HTTP `415`.
- **Giới hạn:** Bản học tập dùng `Regex` chỉ hỗ trợ một trường gốc `assignments` phẳng (chưa hỗ trợ truy vấn lồng, argument, variable, alias hay mutation); hệ thống thực tế sẽ dùng bộ phân tích chuẩn như Hot Chocolate và bổ sung giới hạn độ sâu/độ phức tạp truy vấn.

---

## 6. Giải thích `Dictionary<string, object?>` và `JsonElement`

- **Vì sao Server sử dụng `Dictionary<string, object?>`?**
  - Trong REST, máy chủ thường trả về một DTO/record cố định nên mọi trường đều bị tuần tự hóa ra JSON.
  - Với GraphQL, hình dạng JSON trả về phụ thuộc vào danh sách trường do máy khách gửi lên trong mỗi truy vấn. Nếu dùng một class/record cố định ở `ShapeAssignment`, các trường không được yêu cầu vẫn có thể bị tuần tự hóa thành khóa `null` (gây thừa dữ liệu và sai ngữ nghĩa).
  - `Dictionary<string, object?>` cho phép `ShapeAssignment` chỉ thêm đúng các khóa nằm trong `requestedFields`. Khi `System.Text.Json` tuần tự hóa `Dictionary`, chỉ những khóa được thêm vào từ điển mới xuất hiện trong chuỗi JSON trả về.

- **Vì sao Client sử dụng `JsonElement`?**
  - Vì mỗi màn hình gửi một truy vấn khác nhau (lúc 3 trường, lúc 5 trường, lúc khác lại 3 trường khác), máy khách không nên bị trói buộc vào một DTO cố định chứa đủ tất cả thuộc tính.
  - `JsonElement? Data` của `System.Text.Json` cho phép đọc cấu trúc JSON động tại thời điểm chạy (`TryGetProperty`, `EnumerateArray`, `EnumerateObject`) theo đúng những trường mà truy vấn vừa hỏi.

- **Tại sao GraphQL cần trả đúng trường được yêu cầu?**
  - Để loại bỏ **over-fetching**: giảm kích thước gói tin qua mạng (đặc biệt quan trọng trên thiết bị di động/mạng chậm), giảm chi phí tuần tự hóa/giải tuần tự hóa JSON và không lộ thêm dữ liệu dư thừa ngoài yêu cầu của màn hình.

---

## 7. So sánh REST và GraphQL

| Tiêu chí | REST | GraphQL |
| :--- | :--- | :--- |
| **Điểm cuối** | Nhiều điểm cuối, mỗi điểm cuối gắn với một tài nguyên (ví dụ `/api/assignments`, `/api/users/{id}`). | Một điểm cuối duy nhất cho mọi truy vấn (`POST /graphql`). |
| **Hình dạng dữ liệu** | Máy chủ quyết định cố định cho từng URL; dễ gặp over-fetching hoặc under-fetching. | Máy khách tự chỉ định danh sách trường cần lấy trong thân truy vấn; hình dạng JSON khớp hình dạng truy vấn. |
| **Quan hệ tài nguyên** | Thường phải gọi nhiều điểm cuối rồi ghép ở máy khách, hoặc thêm tham số như `?include=...`. | Lồng trực tiếp các quan hệ trong một truy vấn, máy chủ tự ghép và trả về trong 1 lượt đi–về. |
| **Phiên bản API** | Thường đánh phiên bản qua URL (`/api/v2/...`) hoặc header/query param khi thay đổi cấu trúc. | Ít cần tạo `/v2/`: thêm trường mới vào lược đồ, giữ trường cũ và đánh dấu `@deprecated`. |
| **Bộ nhớ đệm HTTP** | Tận dụng rất tốt cơ chế có sẵn của HTTP (`GET`, `ETag`, `Cache-Control`, proxy, CDN theo URL). | Chủ yếu gửi `POST /graphql` với thân khác nhau nên không cache theo URL được; cần cache ở tầng máy khách (Apollo, Relay) theo đối tượng/trường. |
| **Công cụ kiểm thử** | `curl`, tệp `.http`, Postman, Swagger / OpenAPI. | GraphiQL, Nitro, Apollo Studio, tệp `.http`, `curl`. |
| **Đường cong học tập** | Thấp, quen thuộc với mô hình Web/HTTP truyền thống. | Cao hơn: cần nắm lược đồ (SDL), cú pháp query/mutation, resolver và xử lý lỗi kiểu mới (như bài toán N+1). |

### Tại sao EduSubmit nên giữ REST cho thao tác cốt lõi và sử dụng GraphQL cho bảng điều khiển giảng viên?
- **Giữ REST cho các thao tác cốt lõi** (tạo bài tập, nộp tệp bài làm, đọc trạng thái một lượt nộp) vì các thao tác này có ranh giới tài nguyên rõ ràng, hợp đồng dữ liệu ổn định, tải tệp nhị phân/multipart tự nhiên theo chuẩn HTTP và dễ tận dụng HTTP caching (`ETag`, `Cache-Control`) cho các tài nguyên ít thay đổi.
- **Dùng GraphQL cho bảng điều khiển giảng viên** vì màn hình quản lý của giảng viên cần tổng hợp nhiều thông tin và số liệu tính toán cùng lúc (`submissionCount`, hạn nộp, điểm tối đa, tỉ lệ chấm, sinh viên trễ hạn...), mỗi màn hình hoặc thiết bị lại cần một tổ hợp trường khác nhau. GraphQL giúp gom về một lượt gọi `POST /graphql` duy nhất mà không làm phình thêm hàng loạt URL kiểu `/api/assignments/summary` hay `/api/assignments/dashboard`.

---

## 8. Bài tập cuối chương BT1 – Thêm trường `maxPoints`

Đã hoàn thành đầy đủ BT1 (trang 61):
1. Cập nhật record `Assignment` trong `src/Submission.GraphqlApi/Models/Assignment.cs` với thuộc tính `int MaxPoints`.
2. Cập nhật 3 bài tập mẫu trong `src/Submission.GraphqlApi/Program.cs` với giá trị `MaxPoints` lần lượt là `10`, `10`, `15`.
3. Thêm `"maxPoints"` vào `SupportedAssignmentFields` trong `src/Submission.GraphqlApi/SimpleGraphqlExecutor.cs`.
4. Thêm nhánh `"maxPoints" => assignment.MaxPoints` trong phương thức `ShapeAssignment`.
5. Bổ sung `maxPoints` vào truy vấn bảng điều khiển giảng viên và ca kiểm thử riêng trong `Submission.GraphqlClient` và `requests.http` (Ca 5).

---

## 9. Kết quả chạy thực tế

> Toàn bộ kết quả dưới đây được ghi lại trực tiếp sau khi chạy thật `Submission.GraphqlApi` tại `http://localhost:5000` và `Submission.GraphqlClient`.

### 9.1. Kết quả chạy Client với chức năng 5 (Chạy toàn bộ kiểm thử)

```text
Dang ket noi EduSubmit GraphQL API tai: http://localhost:5000/
=== CHAY TOAN BO KIEM THU EDUSUBMIT GRAPHQL ===

[Ca 1] Truy van danh sach bai tap sinh vien
-------------------------------------------
HTTP 200 OK - JSON tra ve:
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
Doc dong bang JsonElement:
  - id=1, title=Bai tap REST API, isOpen=True
  - id=2, title=Bai tap SignalR, isOpen=True
  - id=3, title=Bai tap GraphQL, isOpen=False

[Ca 2] Truy van bang dieu khien giang vien
------------------------------------------
HTTP 200 OK - JSON tra ve:
{
  "assignments": [
    {
      "id": 1,
      "title": "Bai tap REST API",
      "dueDate": "2026-03-15",
      "submissionCount": 2,
      "maxPoints": 10
    },
    {
      "id": 2,
      "title": "Bai tap SignalR",
      "dueDate": "2026-03-22",
      "submissionCount": 1,
      "maxPoints": 10
    },
    {
      "id": 3,
      "title": "Bai tap GraphQL",
      "dueDate": "2026-03-29",
      "submissionCount": 0,
      "maxPoints": 15
    }
  ]
}
Doc dong bang JsonElement:
  - id=1, title=Bai tap REST API, dueDate=2026-03-15, submissionCount=2, maxPoints=10
  - id=2, title=Bai tap SignalR, dueDate=2026-03-22, submissionCount=1, maxPoints=10
  - id=3, title=Bai tap GraphQL, dueDate=2026-03-29, submissionCount=0, maxPoints=15

[Ca 3 - BT1] Truy van truong maxPoints (id, title, maxPoints)
-------------------------------------------------------------
HTTP 200 OK - JSON tra ve:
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
Doc dong bang JsonElement:
  - id=1, title=Bai tap REST API, maxPoints=10
  - id=2, title=Bai tap SignalR, maxPoints=10
  - id=3, title=Bai tap GraphQL, maxPoints=15

[Ca 4] Truy van loi - truong khong ho tro (score)
-------------------------------------------------
Loi HTTP 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints.

4. So sanh dung luong phan hoi REST vs GraphQL (man hinh sinh vien)
--------------------------------------------------------------------
REST    GET /api/assignments : 653 byte (du moi truong + submissions)
GraphQL POST /graphql        : 189 byte (chi id, title, isOpen)
Tiet kiem                    : 464 byte (giam 71,06%)
Ghi chu: So byte thuc te co the thay doi theo du lieu mau va cach tuan tu hoa JSON.
```

### 9.2. Nhận xét đo dung lượng REST và GraphQL
- Phản hồi `GET /api/assignments` trả về đủ cả `description`, `dueDate`, `maxPoints` và mảng `submissions` nên có kích thước thực tế **653 byte**.
- Phản hồi `POST /graphql` với truy vấn màn hình sinh viên (`id`, `title`, `isOpen`) chỉ có **189 byte** — giảm **464 byte (71,06%)** ngay cả khi dữ liệu mẫu mới chỉ có 3 bài tập và 3 lượt nộp.
- *Lưu ý:* Số byte thực tế đo được phụ thuộc vào dữ liệu mẫu (như có thêm `maxPoints` trong BT1 và mô tả chi tiết từng bài) và cách tuần tự hóa JSON, không cố định ở một con số cứng.

---

## 10. Bảng phá thử (đã chạy thực tế)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Truy vấn trường `Title` (`query { assignments { id Title } }`) | Trả HTTP 400 báo lỗi trường không hỗ trợ vì phân biệt hoa thường. | **HTTP 400** – `{"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints."]}` | `SimpleGraphqlExecutor` dùng `StringComparer.Ordinal` khi đối chiếu với `SupportedAssignmentFields`, nên `Title` khác với `title`. |
| Truy vấn trường `score` (`query { assignments { id title score } }`) | Trả HTTP 400 báo `Truong khong ho tro: score`. | **HTTP 400** – `{"data":null,"errors":["Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints."]}` | `score` không nằm trong lược đồ thu nhỏ `SupportedAssignmentFields`, truy vấn bị chặn ở bước kiểm tra trước khi gọi `ShapeAssignment`. |
| Truy vấn rỗng (`{ "query": "" }`) hoặc `null` (`{ "query": null }`) | Trả HTTP 400 báo lỗi truy vấn không được rỗng. | **HTTP 400** – `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Kiểm tra `string.IsNullOrWhiteSpace(query)` ở nấc 1 của `SimpleGraphqlExecutor.Execute` chặn ngay lập tức. |
| Gọi `GET /graphql?query=assignments` | Trả HTTP 405 vì chỉ ánh xạ `POST`. | **HTTP 405 Method Not Allowed** (thân phản hồi rỗng) | `Program.cs` chỉ đăng ký `app.MapPost("/graphql", ...)` nên phương thức `GET` bị từ chối ở tầng định tuyến ASP.NET Core. |
| Gửi `POST /graphql` thiếu header `Content-Type` | Trả HTTP 415 Unsupported Media Type. | **HTTP 415** – `{"data":null,"errors":["Thieu hoac sai header Content-Type: application/json."]}` | Model binding của Minimal API yêu cầu `Content-Type: application/json`; middleware bắt `BadHttpRequestException` mã 415 và trả JSON gọn, không crash API. |
| Gửi `POST /graphql` với JSON sai định dạng (`{ "query": "query { assignments { id } }"`) | Trả HTTP 400 và máy chủ không bị sập. | **HTTP 400** – `{"data":null,"errors":["Du lieu JSON khong hop le."]}` | Middleware bắt `BadHttpRequestException` mã 400 do `System.Text.Json` ném ra khi thiếu dấu `}` đóng JSON, đảm bảo server tiếp tục chạy bình thường. |
| Tắt API rồi chạy `Submission.GraphqlClient` chọn chức năng 1 | Client báo lỗi kết nối mạng và không crash. | In thông báo: `Khong the ket noi toi API (http://localhost:5000/): No connection could be made because the target machine actively refused it. (localhost:5000)` và quay lại menu. | Khối `try/catch (HttpRequestException)` trong `SendGraphqlQueryAsync` bắt lỗi kết nối TCP khi tiến trình API chưa chạy, giữ Client hoạt động an toàn. |
