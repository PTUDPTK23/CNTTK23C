# EduSubmit GraphQL — `GraphqlSubmissionSystem`

Hệ thống minh họa điểm cuối GraphQL cho bài toán quản lý bài tập **EduSubmit** (ASP.NET Core Minimal API), tích hợp sẵn trường `maxPoints` (Bài tập 1), endpoint REST `GET /api/assignments` để đo hiệu năng và kiểm thử đầy đủ qua `requests.http` + `Submission.GraphqlClient`.

---

## 1. Cấu trúc thư mục & Cách chạy

```text
GraphqlSubmissionSystem/
├─ GraphqlSubmissionSystem.slnx
├─ .gitignore
├─ README.md
├─ requests.http
├─ screenshots/
│  ├─ 01-api-root-browser.png
│  ├─ 02-client-and-benchmark.png
│  └─ 03-http-and-breaking-tests.png
└─ src/
   ├─ Submission.GraphqlApi/
   │  ├─ Properties/launchSettings.json
   │  ├─ Program.cs
   │  └─ SimpleGraphqlExecutor.cs
   └─ Submission.GraphqlClient/
      └─ Program.cs
```

### Khởi tạo & Chạy

```powershell
# Terminal 1: Khởi chạy máy chủ API tại cổng 5000
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2: Chạy máy khách console (3 truy vấn + đo byte REST/GraphQL)
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

---

## 2. Thiết kế

1. **Màn hình cần trường nào?**
   - **Danh sách bài tập sinh viên:** `id`, `title`, `isOpen`, `maxPoints`.
   - **Bảng điều khiển giảng viên:** `id`, `title`, `dueDate`, `submissionCount`.
2. **Kiểu & quan hệ là gì?**
   - `Assignment` (`id`, `title`, `description`, `dueDate`, `isOpen`, `maxPoints`, `submissionCount`) và mỗi `Assignment` có một danh sách `List<Submission>` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   - `POST /graphql` (nhận mọi truy vấn `assignments { ... }`), kèm `GET /` (thông tin dịch vụ) và `GET /api/assignments` (REST để đối chiếu dung lượng).
4. **Resolver lấy dữ liệu từ đâu?**
   - `ShapeAssignment` đọc thẳng các thuộc tính có sẵn (`id`, `title`, `description`, `isOpen`, `maxPoints`), định dạng `dueDate` theo chuẩn `"yyyy-MM-dd"`, và tính động `submissionCount => assignment.Submissions.Count` từ danh sách trong bộ nhớ.
5. **Lỗi & giới hạn?**
   - Kiểm tra 3 nấc trong `SimpleGraphqlExecutor.Execute`: truy vấn rỗng (`400`), sai cú pháp `assignments { ... }` (`400`), hoặc trường ngoài lược đồ hỗ trợ (`400` theo so sánh `StringComparer.Ordinal`).

---

## 3. Giải thích kỹ thuật

- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ (`ShapeAssignment`)?**  
  GraphQL cho phép mỗi màn hình chọn một tập trường khác nhau. Trả về `Dictionary<string, object?>` giúp JSON phản hồi chỉ chứa đúng các khóa được hỏi (các trường không hỏi sẽ vắng mặt hoàn toàn thay vì xuất hiện với giá trị `null`), giải quyết triệt để vấn đề *over-fetching*.
- **Vì sao dùng `JsonElement?` ở máy khách (`GraphqlResponse`)?**  
  Vì cấu trúc JSON trả về thay đổi theo từng truy vấn (truy vấn SV khác truy vấn GV), máy khách không thể cố định một lớp DTO duy nhất. `JsonElement?` cho phép đọc động các trường theo đúng hình dạng truy vấn đã gửi.
- **Tại sao EduSubmit giữ cả REST lẫn GraphQL?**  
  **REST** phù hợp cho các thao tác CRUD/nghiệp vụ cốt lõi có hợp đồng cố định, upload tệp hoặc tận dụng cache HTTP (`GET`, `POST`, `PUT`, `DELETE`). **GraphQL** bổ sung cho các màn hình tổng hợp nhiều biến thể dữ liệu (danh sách di động cần payload nhỏ gọn, bảng điều khiển giảng viên cần trường tính toán) chỉ qua một lượt gọi `POST /graphql` mà không làm phình thêm endpoint REST mới.

---

## 4. Thí nghiệm phá thử

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| `{ assignments { Title } }` (sai hoa thường) | Lỗi `400` vì `Title` viết hoa chữ đầu | `400` `"Truong khong ho tro: Title. Cac truong ho tro: ..."` | Danh sách trường đối chiếu bằng `.Except(..., StringComparer.Ordinal)` nên phân biệt hoa/thường. |
| `{ assignments { title submissions { status } } }` (truy vấn lồng) | Lỗi `400` vì bản Regex chưa hỗ trợ lồng | `400` `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ khớp một cấp `assignments { ... }` chứa chữ cái và khoảng trắng; cặp `{ }` lồng bị từ chối ở nấc 2. |
| `POST /graphql` thiếu header `Content-Type: application/json` | Lỗi `415` do sai định dạng thân gửi lên | `415 Unsupported Media Type` | Minimal API model binding cho `GraphqlRequest` yêu cầu `Content-Type: application/json`. |
| Gọi `GET /graphql` thay vì `POST /graphql` | Lỗi `405` sai phương thức HTTP | `405 Method Not Allowed` | Máy chủ chỉ đăng ký `app.MapPost("/graphql", ...)`. |
| Gửi thân sai khóa JSON `{"q": "query { assignments { id } }"}` | Lỗi `400` truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Thiếu khóa `"query"` khiến thuộc tính `request.Query` nhận giá trị `null` và bị chặn ở nấc 1. |

---

## 5. Kết quả chạy & Minh chứng

### So sánh kích thước phản hồi (đo thực tế qua `Submission.GraphqlClient`)
- **REST `GET /api/assignments`:** `646 byte` (trả đầy đủ tất cả trường và mảng `submissions`).
- **GraphQL `POST /graphql` (`id`, `title`, `isOpen`):** `189 byte`.
- **Tiết kiệm băng thông:** `457 byte` (**70,7%**).

### Bảng phân biệt các ảnh chụp minh chứng

| Tên file ảnh | Minh chứng cho phần nào |
| :--- | :--- |
| `screenshots/01-api-server-real.png` | Build `GraphqlSubmissionSystem.slnx` (`0 Error(s)`) & kiểm tra `GET http://localhost:5000/` |
| `screenshots/02-browser-root-real.png` | Trình duyệt mở `http://localhost:5000/` trả metadata dịch vụ |
| `screenshots/03-browser-rest-real.png` | Trình duyệt mở `http://localhost:5000/api/assignments` (REST đầy đủ) |
| `screenshots/04a-client-queries-real.png` | `Submission.GraphqlClient` — Truy vấn 1 (SV có `maxPoints`) & Truy vấn 2 (bảng điều khiển GV) |
| `screenshots/04b-client-error-and-benchmark-real.png` | `Submission.GraphqlClient` — Truy vấn 3 (lỗi 400 `score`) & đo byte REST (`646 B`) vs GraphQL (`189 B`) |
| `screenshots/05-http-valid-real.png` | `requests.http` — Các ca hợp lệ `200 OK` (`GET /`, SV, GV, REST) |
| `screenshots/06-http-breaking-real.png` | `requests.http` — Các ca lỗi & thí nghiệm phá thử (`400`, `405`, `415`) |

![Build và API Server](screenshots/01-api-server-real.png)
![Trình duyệt mở GET /](screenshots/02-browser-root-real.png)
![Trình duyệt mở REST /api/assignments](screenshots/03-browser-rest-real.png)
![Client Phần 1](screenshots/04a-client-queries-real.png)
![Client Phần 2 và đo byte](screenshots/04b-client-error-and-benchmark-real.png)
![HTTP hợp lệ](screenshots/05-http-valid-real.png)
![HTTP phá thử](screenshots/06-http-breaking-real.png)
