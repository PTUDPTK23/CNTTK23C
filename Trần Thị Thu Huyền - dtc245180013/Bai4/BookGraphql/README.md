# Bài thực hành GraphQL — BookGraphql (ASP.NET Core Minimal API)

Dự án minh họa cơ chế hoạt động cốt lõi của **GraphQL** (nhận truy vấn -> phân tích trường bằng `Regex` -> kiểm tra lược đồ -> bộ phân giải `ShapeBook` bằng `Dictionary` -> trả về `{ data, errors }`) mà không sử dụng thư viện GraphQL bên ngoài.

---

## 1. Cấu trúc thư mục

```text
BookGraphql/
├─ BookGraphql.slnx
├─ .gitignore
├─ README.md
├─ requests.http
├─ screenshots/
│  ├─ 01-api-root-browser.png
│  ├─ 02-build-and-client.png
│  └─ 03-http-tests.png
└─ src/
   ├─ BookGraphql.Api/
   │  ├─ Properties/launchSettings.json
   │  └─ Program.cs
   └─ BookGraphql.Client/
      └─ Program.cs
```

---

## 2. Khởi tạo & Chạy dự án

### Khởi tạo bằng .NET CLI

```powershell
mkdir BookGraphql; cd BookGraphql
dotnet new sln -n BookGraphql
dotnet new gitignore
dotnet new web -n BookGraphql.Api -o src/BookGraphql.Api
dotnet new console -n BookGraphql.Client -o src/BookGraphql.Client
dotnet sln add src/BookGraphql.Api/BookGraphql.Api.csproj src/BookGraphql.Client/BookGraphql.Client.csproj
dotnet build
```

### Chạy ứng dụng (2 tiến trình độc lập)

- **Terminal 1 — Máy chủ API (cổng `5200`):**
  ```powershell
  dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
  ```
- **Terminal 2 — Máy khách Console:**
  ```powershell
  dotnet run --project src/BookGraphql.Client -- http://localhost:5200
  ```
- Hoặc mở file [`requests.http`](requests.http) trong VS Code (cài extension **REST Client**) và bấm **Send Request** cho từng ca kiểm thử.

---

## 3. Cơ chế xử lý & Giải thích kỹ thuật

- **Phân tích truy vấn (`ParseBookFields`):** Dùng `Regex` tìm khối `books { ... }` và tách danh sách trường không trùng lặp bằng `Distinct(StringComparer.Ordinal)`.
- **Kiểm tra 4 nấc (`ExecuteQuery`):**
  1. Truy vấn rỗng/null -> `400` `"Truy van GraphQL khong duoc rong."`
  2. Không khớp dạng `books { ... }` -> `400` `"Truy van can co dang: query { books { id title } }."`
  3. Có trường ngoài `["id", "title", "author", "year", "genre"]` -> `400` `"Truong khong ho tro: <tên trường>. Cac truong ho tro: id, title, author, year, genre"`
  4. Định hình dữ liệu từng cuốn qua `ShapeBook` -> `200 OK` `{ "data": { "books": [...] }, "errors": null }`.
- **Máy chủ dùng `Dictionary<string, object?>` trong `ShapeBook`:** Hình dạng JSON trả về phụ thuộc vào danh sách trường máy khách gửi lên. Dùng `Dictionary` giúp chỉ đưa đúng các khóa được hỏi vào JSON (các trường không hỏi sẽ không có mặt trong payload, tránh over-fetching).
- **Máy khách dùng `JsonElement? Data` trong `GraphqlResponse`:** Vì mỗi truy vấn trả về tập trường khác nhau, máy khách không dùng DTO cố định mà đọc linh hoạt bằng `JsonElement?`.
- **`[JsonIgnore]` trên `HasErrors`:** Giúp thuộc tính nội bộ `HasErrors` của `GraphqlResponse` không bị tuần tự hóa ra JSON phản hồi, giữ đúng cấu trúc `{ "data": ..., "errors": ... }`.

---

## 4. Bảng phá thử (Kiểm thử biên & Lỗi)

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
| :--- | :--- | :--- | :--- |
| `{ books { Title } }` | Lỗi 400 trường lạ | `400` `"Truong khong ho tro: Title..."` | Kiểm tra trường bằng `StringComparer.Ordinal` (phân biệt hoa/thường). |
| `{ book(id: 1) { title } }` | Lỗi 400 sai cú pháp | `400` `"Truy van can co dang: query { books { id title } }."` | Bản tối giản dùng Regex tìm `books { ... }`, chưa hỗ trợ `book` hay argument. |
| `{ "query": "" }` | Lỗi 400 truy vấn rỗng | `400` `"Truy van GraphQL khong duoc rong."` | Bị chặn ở Nấc 1 trong `ExecuteQuery`. |
| `{ books { id price } }` | Lỗi 400 trường không tồn tại | `400` `"Truong khong ho tro: price..."` | Trường `price` không nằm trong tập hỗ trợ ở Nấc 3. |
| `GET /graphql` | Lỗi 405 sai phương thức | `405 Method Not Allowed` | Endpoint chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| `POST /graphql` không có `Content-Type: application/json` | Lỗi 415 | `415 Unsupported Media Type` | Model binding `(GraphqlRequest request)` yêu cầu thân JSON. |

---

## 5. Kết quả chạy & Ảnh chụp minh chứng

| Tên file ảnh | Minh chứng cho phần nào |
| :--- | :--- |
| `screenshots/01-api-server-real.png` | Build `BookGraphql.slnx` (`0 Error(s)`) & kiểm tra `GET http://localhost:5200/` |
| `screenshots/02-browser-root-real.png` | Trình duyệt mở `http://localhost:5200/` trả JSON thông tin dịch vụ |
| `screenshots/03a-client-compact-real.png` | `BookGraphql.Client` — Truy vấn 1 (rút gọn `id`, `title`) |
| `screenshots/03b-client-full-and-error-real.png` | `BookGraphql.Client` — Truy vấn 2 (đầy đủ 5 trường) & Truy vấn 3 (lỗi 400 `price`) |
| `screenshots/04-http-valid-real.png` | `requests.http` — Các ca hợp lệ `200 OK` (`GET /`, rút gọn, đầy đủ) |
| `screenshots/05-http-errors-real.png` | `requests.http` — Các ca lỗi & phá thử (`400`, `405`, `415`) |

![Build và API Server](screenshots/01-api-server-real.png)
![Trình duyệt mở GET /](screenshots/02-browser-root-real.png)
![Client Phần 1](screenshots/03a-client-compact-real.png)
![Client Phần 2](screenshots/03b-client-full-and-error-real.png)
![HTTP hợp lệ](screenshots/04-http-valid-real.png)
![HTTP lỗi và phá thử](screenshots/05-http-errors-real.png)
