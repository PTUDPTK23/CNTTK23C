# Bài 4: REST và GraphQL

## Trả lời 3 câu hỏi đầu giờ
1. Một API phục vụ được cả màn hình 2 trường và 5 trường nếu dùng GraphQL: máy khách tự mô tả danh sách trường trong truy vấn, cùng gọi `POST /graphql` nhưng nhận 2 hình dạng JSON khác nhau.
2. Màn hình chi tiết lượt nộp cần 4 tài nguyên: REST phải gọi 4 lượt đi-về (mất ~400 ms nếu mỗi lượt 100 ms), còn GraphQL gộp thành 1 truy vấn lồng để máy chủ tự ghép.
3. Chỉ nên thêm GraphQL khi có nhiều màn hình cần tổ hợp dữ liệu khác nhau hoặc mạng di động cần tiết kiệm băng thông; không bỏ REST vì REST vẫn phù hợp cho thao tác cốt lõi, tải file và đệm HTTP.

## Phần 2: BookGraphql

### Bước 1: build
![bookgraphql-build](BookGraphql/images/bookgraphql-build.png)
Thấy: `dotnet build` báo `Build succeeded, 0 Error(s)`.
Giải thích: tạo solution `BookGraphql` gồm 2 project `BookGraphql.Api` và `BookGraphql.Client`, không dùng thêm gói NuGet GraphQL nào.

### Bước 2-8: Kết quả chạy 2 tiến trình (3 truy vấn cùng `POST /graphql`)
![bookgraphql-client](BookGraphql/images/bookgraphql-client.png)
Thấy: máy chủ chạy ở cổng `5200`, máy khách gửi 3 truy vấn (`compactQuery` chỉ lấy `id, title`; `fullQuery` lấy đủ 5 trường; `invalidQuery` hỏi trường `price`) nhận lần lượt 200 (2 khóa), 200 (5 khóa) và `Loi 400: Truong khong ho tro: price`.
Giải thích: cùng một endpoint `POST /graphql` nhưng dữ liệu JSON trả về đổi hình dạng theo danh sách trường trong truy vấn; trường ngoài lược đồ bị chặn ở nấc 3 và trả 400.

## Phần 3: EduSubmit (GraphqlSubmissionSystem)

### Bước 1: build
![edusubmit-build](GraphqlSubmissionSystem/images/edusubmit-build.png)
Thấy: `dotnet build` báo `Build succeeded, 0 Error(s)`.
Giải thích: tạo solution `GraphqlSubmissionSystem` gồm `Submission.GraphqlApi` (có thêm `SimpleGraphqlExecutor.cs`) và `Submission.GraphqlClient`.

### Bước 2-7: Kết quả chạy máy khách, BT1 `maxPoints` và đo byte REST vs GraphQL
![edusubmit-client](GraphqlSubmissionSystem/images/edusubmit-client.png)
Thấy:
- Truy vấn gọn cho màn hình danh sách sinh viên trả 3 khóa (`id, title, isOpen`).
- Truy vấn bảng điều khiển giảng viên trả 5 khóa (`id, title, dueDate, submissionCount, maxPoints`), trong đó `submissionCount` tính từ `Submissions.Count` (2, 1, 0) và `maxPoints` là trường mở rộng BT1 (10, 10, 15).
- Truy vấn lỗi hỏi `score` trả `Loi 400: Truong khong ho tro: score`.
- Đo kích thước phản hồi màn hình danh sách: REST `GET /api/assignments` là `636 byte`, GraphQL `POST /graphql` là `189 byte` (tiết kiệm `447 byte`, nhẹ hơn ~70,3%).

Giải thích: GraphQL chỉ trả đúng các trường màn hình cần, không gửi kèm `description` và mảng `submissions` nên nhẹ hơn nhiều so với REST.

### Bước 8: requests.http và phá thử
![edusubmit-requests](GraphqlSubmissionSystem/images/edusubmit-requests.png)
Thấy: chạy các ca trong `GraphqlSubmissionSystem/requests.http` trả đúng các mã `200`, `400`, `405`, `415`.

| Thao tác (`requests.http`) | Dự đoán | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| `{ assignments { Title } }` | 400 báo lỗi trường | 400 `"Truong khong ho tro: Title..."` | So khớp dùng `StringComparer.Ordinal` nên phân biệt hoa thường |
| `{ assignments { title submissions { status } } }` | 400 sai cú pháp | 400 `"Truy van can co dang..."` | Parser Regex học tập chưa hỗ trợ truy vấn lồng |
| `{ assignment(id: 1) { title } }` | 400 sai cú pháp | 400 `"Truy van can co dang..."` | Regex chỉ khớp `assignments { ... }`, chưa hỗ trợ argument |
| `{ assignments { id id title } }` | 200, `id` chỉ có 1 lần | 200, mỗi phần tử chỉ có 1 khóa `id` | `Distinct(StringComparer.Ordinal)` tự bỏ trường trùng |
| `query { banana { id } assignments { id } }` | 200, bỏ qua `banana` | 200, chỉ trả `assignments` | Regex chỉ tìm đoạn khớp `assignments`, bỏ qua phần ngoài |
| `POST /graphql` thiếu `Content-Type` | 415 | 415 `Unsupported Media Type` | ASP.NET Core yêu cầu `Content-Type: application/json` khi đọc JSON |
| `GET /graphql?query=...` | 405 | 405 `Method Not Allowed` | Máy chủ chỉ ánh xạ `MapPost("/graphql", ...)`, không có `GET` |
| Thân `{"q": "..."}` | 400 báo rỗng | 400 `"Truy van GraphQL khong duoc rong."` | Sai tên khóa `q` nên `request.Query` là `null`, bị chặn ở nấc 1 |

## Thiết kế

### 5 câu hỏi thiết kế cho EduSubmit
1. **Trường nào?** Danh sách SV cần `id, title, isOpen`; bảng điều khiển GV cần `id, title, dueDate, submissionCount` (mở rộng BT1 thêm `maxPoints`).
2. **Kiểu, quan hệ?** `Assignment { id, title, description, dueDate, isOpen, submissionCount, maxPoints }`; một `Assignment` có nhiều `Submission` (`studentCode, status`).
3. **Điểm vào?** `Query.assignments` (không tham số trong bản giáo trình), gọi qua một điểm cuối `POST /graphql`.
4. **Resolver?** Các trường `id, title, description, isOpen, maxPoints` đọc thuộc tính có sẵn; `dueDate` định dạng `yyyy-MM-dd`; `submissionCount` đếm `assignment.Submissions.Count`.
5. **Lỗi?** Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc có trường ngoài `SupportedAssignmentFields` đều trả `400` kèm `errors`; hợp lệ trả `200` kèm `data` (`HasErrors` gắn `[JsonIgnore]` để không thừa khóa JSON).

### Vì sao dùng `Dictionary<string, object?>` và `JsonElement?`
- Máy chủ dùng `Dictionary<string, object?>` vì mỗi truy vấn hỏi một tập trường khác nhau; khóa nào được hỏi mới thêm vào từ điển, các trường không hỏi sẽ không có khóa trong JSON (không phải `null`).
- Máy khách dùng `JsonElement?` vì hình dạng `data` thay đổi theo từng truy vấn, không phải tạo nhiều DTO cố định cho từng màn hình.

### REST hay GraphQL cho EduSubmit?
- **REST** dùng cho các thao tác cốt lõi (tạo bài tập, nộp bài, tải file bài nộp, đọc trạng thái lượt nộp) vì hợp đồng rõ ràng, dễ đệm HTTP.
- **GraphQL** dùng cho bảng điều khiển giảng viên và màn hình tổng hợp nhiều dữ liệu (số lượt nộp, hạn nộp, điểm tối đa...) để giảm thừa dữ liệu và giảm lượt đi-về.
- Kết hợp cả hai (cùng SignalR ở Bài 3 cho đẩy trạng thái thời gian thực) là phù hợp nhất cho EduSubmit.
