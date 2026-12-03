# Bài 4 – REST và GraphQL: EduSubmit (`GraphqlSubmissionSystem`)

## 1. Giới thiệu Bài 4
Bài thực hành **Bài 4: Các kiểu API phía máy khách – REST và GraphQL** triển khai hệ thống **EduSubmit GraphQL** (`GraphqlSubmissionSystem`), minh họa cách một máy chủ ASP.NET Core Minimal API cung cấp đồng thời cả **REST API** truyền thống (`/api/assignments`) và **GraphQL API** tối giản tại một điểm cuối duy nhất (`POST /graphql`).

---

## 2. Mục tiêu thực hành
- Hiểu ba hạn chế của REST khi giao diện có nhiều màn hình: **truy xuất thừa (over-fetching)**, **truy xuất thiếu (under-fetching)** và **phình điểm cuối**.
- Hiểu cơ chế GraphQL: **Lược đồ (Schema)**, **Truy vấn (Query)**, **Bộ phân giải (Resolver)** và định dạng phản hồi `{ "data", "errors" }`.
- Tự xây dựng lớp `SimpleGraphqlExecutor` bằng `Regex` và `Dictionary<string, object?>` để nắm rõ toàn bộ luồng xử lý bên trong một máy chủ GraphQL.
- Xây dựng Console Client dùng `HttpClient` và `JsonElement` phục vụ nhiều màn hình khác nhau trên cùng một URL `/graphql`.
- Hoàn thành đủ 4 bài tập mở rộng **BT1 (`maxPoints`)**, **BT2 (truy vấn lồng `submissions`)**, **BT3 (đo hiệu năng 10 lần)** và **BT4 (thiết kế lược đồ bảng điều khiển giảng viên)**.

---

## 3. Công nghệ sử dụng
- **Ngôn ngữ**: C# (sử dụng raw string literal `"""..."""`, `record`, pattern matching).
- **Nền tảng**: .NET 10 (`net10.0`).
- **Máy chủ**: ASP.NET Core Minimal API (`MapGet`, `MapPost`), không cài thư viện GraphQL bên ngoài, không dùng cơ sở dữ liệu (dữ liệu lưu trong `List<Assignment>` trong bộ nhớ).
- **Xử lý GraphQL**: `System.Text.RegularExpressions.Regex`, bộ phân tích đệ quy tối giản cho BT2, `Dictionary<string, object?>`.
- **Máy khách**: Console Application dùng `HttpClient` (`PostAsJsonAsync`, `ReadAsByteArrayAsync`) và `System.Text.Json.JsonElement`.
- **Kiểm thử**: REST Client trong VS Code (`requests.http`) và chạy thực tế bằng PowerShell.

---

## 4. Cấu trúc solution

```text
Bai4/
├── .gitignore
└── GraphqlSubmissionSystem/
    ├── GraphqlSubmissionSystem.slnx
    ├── requests.http
    ├── README.md
    ├── .gitignore
    └── src/
        ├── Submission.GraphqlApi/
        │   ├── Program.cs
        │   ├── SimpleGraphqlExecutor.cs
        │   ├── Submission.GraphqlApi.csproj
        │   ├── appsettings.json
        │   ├── appsettings.Development.json
        │   └── Properties/launchSettings.json
        └── Submission.GraphqlClient/
            ├── Program.cs
            └── Submission.GraphqlClient.csproj
```

---

## 5. Mô hình dữ liệu `Assignment` và `Submission`

Trong [Program.cs (API)](src/Submission.GraphqlApi/Program.cs):

```csharp
public record Submission(
    string StudentCode,
    string Status
);

public record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    List<Submission> Submissions,
    int MaxPoints
);
```

### Dữ liệu mẫu trong bộ nhớ
- **Bài tập 1** (đúng theo tài liệu trang 55): `Id = 1`, `Title = "Bai tap REST API"`, `Description = "Xay dung API quan ly bai tap va luot nop."`, `DueDate = 2026-03-15`, `IsOpen = true`, `Submissions = [("SV001", "received"), ("SV002", "graded")]`.
- **Bài tập 2**: `Id = 2`, `Title = "Bai tap SignalR"`, `IsOpen = true`, `Submissions = [("SV001", "processing")]`. *(Lưu ý: `Description = "Xay dung ung dung realtime day trang thai luot nop."` và `DueDate = 2026-03-22` là dữ liệu mẫu bổ sung hợp lý cho các trường không ghi chi tiết trong slide).*
- **Bài tập 3**: `Id = 3`, `Title = "Bai tap GraphQL"`, `IsOpen = false`, `Submissions = []`. *(Lưu ý: `Description = "Xay dung diem cuoi /graphql chon truong dong cho EduSubmit."` và `DueDate = 2026-03-29` là dữ liệu mẫu bổ sung).*
- **Trường mở rộng BT1 (`MaxPoints`)**: cả 3 bài tập được gán giá trị mẫu `MaxPoints = 10`.

---

## 6. Kiến trúc REST + GraphQL và 5 câu hỏi thiết kế

Máy chủ `Submission.GraphqlApi` lắng nghe mặc định tại `http://localhost:5000` và mở cùng một kho dữ liệu `List<Assignment>` qua 2 kiểu API:
- `GET /`: trả thông tin dịch vụ (`{ "service": "EduSubmitGraphqlApi", "graphqlEndpoint": "/graphql" }`).
- `GET /api/assignments`: trả toàn bộ 7 thuộc tính của mỗi `Assignment` (dùng để so sánh dung lượng với GraphQL).
- `POST /graphql`: tiếp nhận `GraphqlRequest(string? Query)`, gọi `SimpleGraphqlExecutor.Execute(request.Query)` và trả `200 OK` hoặc `400 Bad Request`.

### Trả lời 5 câu hỏi thiết kế bắt buộc (trang 52)
1. **Câu 1 – Màn hình cần trường nào?**
   - Danh sách sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
2. **Câu 2 – Kiểu và quan hệ là gì?**
   - Kiểu `Assignment` gồm: `id`, `title`, `description`, `dueDate`, `isOpen`, `submissionCount` (và trường mở rộng BT1 `maxPoints`).
   - Quan hệ 1–nhiều: một `Assignment` có nhiều `Submission` (`studentCode`, `status`).
3. **Câu 3 – Điểm vào ở đâu?**
   - `Query.assignments` (không tham số trong bản giáo trình).
   - Giao tiếp qua `HTTP POST /graphql`.
4. **Câu 4 – Resolver lấy dữ liệu từ đâu?**
   - Năm trường cơ bản (`id`, `title`, `description`, `isOpen`, và BT1 `maxPoints`) đọc trực tiếp từ thuộc tính của `Assignment`.
   - `dueDate` định dạng `DueDate.ToString("yyyy-MM-dd")`.
   - `submissionCount` là trường tính ra bằng `assignment.Submissions.Count`.
5. **Câu 5 – Lỗi xử lý thế nào?**
   - Query rỗng, sai cấu trúc hoặc chứa trường không hỗ trợ: trả `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Truy vấn hợp lệ: trả `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

---

## 7. Mô tả `SimpleGraphqlExecutor`
Lớp `SimpleGraphqlExecutor` được tách riêng trong [SimpleGraphqlExecutor.cs](src/Submission.GraphqlApi/SimpleGraphqlExecutor.cs), khởi tạo **một lần** tại `Program.cs` và tái sử dụng cho mọi request `POST /graphql`. Lớp giữ:
- Danh sách `SupportedAssignmentFields` (`id`, `title`, `description`, `dueDate`, `isOpen`, `submissionCount`, `maxPoints`) đóng vai trò **lược đồ thu nhỏ**.
- Danh sách `SupportedSubmissionFields` (`studentCode`, `status`) phục vụ **BT2**.
- Kiểu `GraphqlResponse(Dictionary<string, object?>? Data, string[]? Errors)` với thuộc tính `[JsonIgnore] public bool HasErrors` để không rò rỉ khóa `hasErrors` ra JSON.

---

## 8. Giải thích `ParseAssignmentFields`
Hàm `ParseAssignmentFields(string query)` dùng biểu thức chính quy (Regex) để phân tích truy vấn phẳng:
1. Chuẩn hóa khoảng trắng nhiều dấu cách/xuống dòng về một dấu cách bằng `Regex.Replace(query, @"\s+", " ")`.
2. Khớp mẫu `assignments\s*\{\s*(?<fields>[A-Za-z\s]+?)\s*\}` (không phân biệt hoa thường cho từ khóa `assignments`).
3. Tách chuỗi trong nhóm `fields` theo dấu cách (`RemoveEmptyEntries | TrimEntries`).
4. Loại bỏ trường trùng lặp nhưng giữ nguyên thứ tự bằng `.Distinct(StringComparer.Ordinal).ToList()`.

> **Giới hạn bản tối giản & mở rộng BT2**: Bản Regex không hỗ trợ argument (`assignment(id: 1)`), alias hay variable. Khi máy khách gửi truy vấn lồng dạng `{ assignments { title submissions { studentCode status } } }` (**BT2**), `ParseAssignmentFields` trả rỗng và `Execute` chuyển sang bộ phân tích đệ quy `TryParseNestedAssignmentQuery` để đọc khối `submissions { ... }` theo từng cấp.

---

## 9. Giải thích `Execute` và 3 nấc kiểm tra
Hàm `Execute(string? query)` xử lý lần lượt theo 4 bước (3 nấc kiểm tra trước khi chạm dữ liệu):
- **Nấc 1 – Kiểm tra rỗng**: nếu `string.IsNullOrWhiteSpace(query)` → trả lỗi `400`: `"Truy van GraphQL khong duoc rong."`.
- **Nấc 2 – Kiểm tra cấu trúc**: phân tích bằng `ParseAssignmentFields` (hoặc `TryParseNestedAssignmentQuery` cho BT2); nếu không hợp lệ hoặc rỗng → trả lỗi `400`: `"Truy van can co dang: query { assignments { id title } }."`.
- **Nấc 3 – Kiểm tra lược đồ**: dùng `.Except(SupportedAssignmentFields, StringComparer.Ordinal)` để kiểm tra phân biệt chữ hoa/thường (`title` hợp lệ, `Title` hoặc `score` bị từ chối) → trả lỗi `400`: `"Truong khong ho tro: <ten_truong>."`.
- **Nấc 4 – Thực thi và định hình**: chỉ khi vượt qua cả 3 nấc mới duyệt `_assignments` và gọi `ShapeAssignment(...)` để tạo phản hồi `200 OK`.

---

## 10. Giải thích `ShapeAssignment` và resolver
Hàm `ShapeAssignment(Assignment assignment, IReadOnlyList<string> requestedFields, ...)` đóng vai trò **resolver mức đối tượng**:
- Duyệt từng trường trong `requestedFields` và dùng biểu thức `switch` ánh xạ sang giá trị tương ứng (`id`, `title`, `description`, `dueDate` định dạng `yyyy-MM-dd`, `isOpen`, `submissionCount` = `assignment.Submissions.Count`, `maxPoints` = `assignment.MaxPoints`).
- Với **BT2**, khi máy khách chọn `submissions { ... }`, hàm `ShapeSubmission` chỉ lấy đúng các trường con (`studentCode`, `status`) mà không trả thừa thuộc tính khác.
- Chỉ các khóa được hỏi mới có mặt trong JSON trả về.

---

## 11. Giải thích `Dictionary`
Trong `ShapeAssignment`, `Dictionary<string, object?>` được dùng làm **bộ định hình JSON động** phía máy chủ:
- Chỉ thêm đúng các khóa (`field`) mà máy khách yêu cầu trong truy vấn.
- Giúp máy chủ trả về nhiều hình dạng JSON khác nhau từ cùng một `Assignment` mà **không cần tạo hàng loạt class DTO cố định** cho từng màn hình.
- Các trường không được chọn hoàn toàn không xuất hiện trong JSON (khác với việc gán giá trị `null`).

---

## 12. Giải thích `JsonElement`
Ở phía máy khách ([Program.cs (Client)](src/Submission.GraphqlClient/Program.cs)), phản hồi được đọc bằng `GraphqlClientResponse(JsonElement? Data, string[]? Errors)`:
- Vì mỗi truy vấn GraphQL có thể chọn tập trường khác nhau (lúc 3 trường, lúc 4 trường, lúc có mảng lồng `submissions`), máy khách **không dùng DTO cố định** để giải tuần tự hóa toàn bộ `data`.
- `JsonElement` cho phép đọc động mọi hình dạng JSON trả về từ `/graphql` sau khi đã kiểm tra `response.IsSuccessStatusCode` và `Errors`.

---

## 13. Hai màn hình sử dụng chung một URL `/graphql`
Cùng gửi `POST http://localhost:5000/graphql` với `SendGraphqlQueryAsync`:
- **Màn hình danh sách sinh viên** (`compactQuery`) chỉ xin `id`, `title`, `isOpen` → nhận 3 trường mỗi bài tập.
- **Màn hình bảng điều khiển giảng viên** (`dashboardQuery`) xin `id`, `title`, `dueDate`, `submissionCount` → nhận 4 trường mỗi bài tập (trong đó `submissionCount` tự tính là `2`, `1`, `0`).
- Máy chủ **không phải mở thêm endpoint mới** như `/api/assignments/summary` hay `/api/assignments/dashboard`.

---

## 14. Kết quả kiểm thử `requests.http`

Tất cả 13 ca trong [requests.http](requests.http) đã được kiểm thử trực tiếp với máy chủ đang chạy:

| Ca | Yêu cầu | Mã HTTP thực tế | Kết quả phản hồi tóm tắt |
|---|---|---|---|
| Ca 1 | `GET /` | `200 OK` | `{"service":"EduSubmitGraphqlApi","graphqlEndpoint":"/graphql"}` |
| Ca 2 | `POST /graphql` (`id title isOpen`) | `200 OK` | `data.assignments` có đúng 3 trường `id`, `title`, `isOpen`; `errors: null` |
| Ca 3 | `POST /graphql` (`id title dueDate submissionCount`) | `200 OK` | `submissionCount` tương ứng `2`, `1`, `0`; `dueDate` dạng `yyyy-MM-dd` |
| Ca 4 | `POST /graphql` (`id score`) | `400 Bad Request` | `{"data":null,"errors":["Truong khong ho tro: score."]}` |
| Ca 5 | `POST /graphql` (`query: ""`) | `400 Bad Request` | `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` |
| Ca 6 | `POST /graphql` (`Title`) | `400 Bad Request` | `{"data":null,"errors":["Truong khong ho tro: Title."]}` |
| Ca 7 | `POST /graphql` thiếu `Content-Type` | `415 Unsupported Media Type` | Thân phản hồi rỗng (`0 byte`) |
| Ca 8 | `GET /graphql` | `405 Method Not Allowed` | Thân phản hồi rỗng (`0 byte`) |
| Ca 9 | `POST /graphql` khóa `"q"` thay vì `"query"` | `400 Bad Request` | `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` |
| Ca 10 | `POST /graphql` BT1 (`id title maxPoints`) | `200 OK` | Có `maxPoints: 10` kiểu số nguyên ở cả 3 bài tập |
| Ca 11 | `GET /api/assignments` (REST) | `200 OK` | Đủ 7 thuộc tính kể cả mảng `submissions` và `maxPoints` (`647 byte`) |
| Ca 12 | `POST /graphql` (`id id title`) | `200 OK` | Chỉ trả `id` một lần và `title` (`146 byte`) |
| Ca 13 | `POST /graphql` BT2 (`title submissions { studentCode status }`) | `200 OK` | Trả danh sách `submissions` lồng đúng theo từng bài tập (`306 byte`) |

---

## 15. Kết quả đo byte REST và GraphQL (số đo thực tế)

### A. So sánh 1 lần gọi cho màn hình danh sách sinh viên (`id, title, isOpen`)
- **REST `GET /api/assignments`**: **647 byte** (trả đủ 7 trường).
- **GraphQL `POST /graphql`**: **189 byte** (chỉ trả `id`, `title`, `isOpen`).
- **Mức giảm dung lượng thực tế**: **70,8%**.

### B. Bài tập BT3 – Đo hiệu năng 10 lần gọi liên tiếp (`id, title`)
Đo trực tiếp bằng `ReadAsByteArrayAsync().Length` và `System.Diagnostics.Stopwatch` trong `Submission.GraphqlClient`:

| Phương thức (10 lần gọi) | Tổng byte | Byte/lần | Thời gian (ms) |
|---|---:|---:|---:|
| REST `GET /api/assignments` | 6.470 | 647,0 | 3,51 ms |
| GraphQL `POST /graphql` (`id title`) | 1.460 | 146,0 | 4,50 ms |

- **Mức giảm dung lượng (10 lần)**: **77,4%** (nhỏ hơn ~4,43 lần so với REST).
- **Giải thích**: GraphQL gửi ít byte hơn hẳn vì loại bỏ `description`, `dueDate`, `isOpen`, mảng `submissions` và `maxPoints`. Tuy nhiên khi chạy trên cùng máy (`localhost`) gần như không có độ trễ mạng, nên thời gian xử lý của GraphQL tương đương hoặc nhỉnh hơn REST một chút (`4,50 ms` so với `3,51 ms`) vì máy chủ phải phân tích chuỗi truy vấn bằng `Regex` và dựng `Dictionary<string, object?>` động. Trên mạng di động có băng thông hạn chế và độ trễ cao, lượng byte nhỏ hơn giúp GraphQL truyền tải nhanh hơn rõ rệt.

---

## 16. Bảng phá thử

| Thao tác | Dự đoán | Kết quả thực tế | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | Lỗi `400` vì sai chữ hoa thường | `400 Bad Request`: `"Truong khong ho tro: Title."` | Kiểm tra trường dùng `StringComparer.Ordinal` nên phân biệt hoa thường |
| `{ assignments { id id title } }` | Trả `200`, không lặp khóa `id` | `200 OK`, chỉ có 1 khóa `id` và 1 khóa `title` (`146 byte`) | `ParseAssignmentFields` dùng `.Distinct(StringComparer.Ordinal)` |
| `{ assignment(id: 1) { title } }` | Lỗi `400` vì chưa hỗ trợ argument | `400 Bad Request`: `"Truy van can co dang: query { assignments { id title } }."` | Bộ phân tích tối giản chưa hỗ trợ cú pháp argument `(id: 1)` |
| `POST /graphql` thiếu `Content-Type` | Lỗi `415` vì thiếu header JSON | `415 Unsupported Media Type` | Minimal API model binding yêu cầu `Content-Type: application/json` |
| `GET /graphql` | Lỗi `405` vì sai phương thức HTTP | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)` |
| Body JSON `{"q": "query { assignments { id title } }"}` | Lỗi `400` vì `Query` bị `null` | `400 Bad Request`: `"Truy van GraphQL khong duoc rong."` | `GraphqlRequest` tìm khóa `"query"`; khóa `"q"` khiến `request.Query` là `null` |
| Tắt server rồi chạy `Submission.GraphqlClient` | Bắt `HttpRequestException`, không sập | In thông báo tiếng Việt hướng dẫn bật API và thoát gọn (`ExitCode = 0`) | Hàm `SendGraphqlQueryAsync` bắt `HttpRequestException` thay vì ném lỗi ra ngoài |
| `query { banana { id } assignments { id } }` | Regex chỉ tìm `assignments`, bỏ qua `banana` | `200 OK`, trả 3 bài tập chỉ có `"id"` (`67 byte`) | Hạn chế của bộ phân tích Regex tối giản so với parser chuẩn (lý do dùng thư viện thật) |

---

## 17. Hướng dẫn chạy API và Client

Mở hai cửa sổ PowerShell tại thư mục `GraphqlSubmissionSystem/`:

**Terminal 1 – Chạy API (`http://localhost:5000`):**
```powershell
dotnet run --project .\src\Submission.GraphqlApi\Submission.GraphqlApi.csproj --urls http://localhost:5000
```

**Terminal 2 – Chạy Console Client:**
```powershell
dotnet run --project .\src\Submission.GraphqlClient\Submission.GraphqlClient.csproj -- http://localhost:5000
```

**Kiểm thử nhanh bằng VS Code REST Client:** mở [requests.http](requests.http) và bấm **Send Request** phía trên từng mục `###`.

---

## 18. Kết luận REST hay GraphQL trong EduSubmit & thiết kế BT4

### Kết luận lựa chọn công nghệ cho EduSubmit
- **Không thay thế hoàn toàn REST bằng GraphQL**: hai kiểu API bổ trợ cho nhau trên cùng một kho dữ liệu.
- **Giữ REST** cho các thao tác cốt lõi và hợp đồng cố định: tạo bài tập, nộp bài (`POST`), đọc chi tiết một lượt nộp (`GET`), tải tệp và tận dụng bộ nhớ đệm HTTP (ETag, Cache-Control).
- **Dùng GraphQL** cho các màn hình đọc tổ hợp nhiều trường hoặc nhiều biến thể giao diện (danh sách gọn trên di động, bảng điều khiển giảng viên) để tránh **truy xuất thừa**, **truy xuất thiếu** và **phình điểm cuối**.

### BT4 – Lược đồ SDL tham khảo cho bảng điều khiển giảng viên *(chỉ trình bày thiết kế)*
> Lưu ý: Đây là lược đồ thiết kế SDL tham khảo theo yêu cầu BT4; chưa cài đặt dữ liệu `gradedRate` và `lateStudents` trong mã nguồn thực thi.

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
