# Bài 4 - REST và GraphQL

Tài liệu gốc: `Bai4_REST-va-GraphQL.pdf`. Hai solution trong thư mục này là các bài thực hành độc lập, dùng .NET 10 và không cần gói NuGet ngoài.

## Chạy và kiểm tra

Mở hai terminal PowerShell cho mỗi solution.

### BookGraphql

Terminal 1:

```powershell
cd BookGraphql
dotnet run --project src\BookGraphql.Api --urls http://localhost:5200
```

Terminal 2:

```powershell
cd BookGraphql
dotnet run --project src\BookGraphql.Client -- http://localhost:5200
```

Client in kết quả của truy vấn rút gọn (id, title), truy vấn đầy đủ (5 trường), rồi hiển thị lỗi 400 cho trường `price`. SDL tham khảo nằm trong [BookGraphql/schema.graphql](BookGraphql/schema.graphql); các ca HTTP bổ sung nằm trong [BookGraphql/requests.http](BookGraphql/requests.http).

### EduSubmit GraphQL

Terminal 1:

```powershell
cd GraphqlSubmissionSystem
dotnet run --project src\Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2:

```powershell
cd GraphqlSubmissionSystem
dotnet run --project src\Submission.GraphqlClient -- http://localhost:5000
```

Client minh họa màn hình danh sách sinh viên, bảng điều khiển giảng viên, truy vấn lồng BT2, truy vấn lỗi và benchmark 10 lần cho REST/GraphQL. SDL tham khảo nằm trong [GraphqlSubmissionSystem/schema.graphql](GraphqlSubmissionSystem/schema.graphql); các ca HTTP nằm trong [GraphqlSubmissionSystem/requests.http](GraphqlSubmissionSystem/requests.http).

Build riêng:

```powershell
dotnet build BookGraphql\BookGraphql.slnx
dotnet build GraphqlSubmissionSystem\GraphqlSubmissionSystem.slnx
```

## Thiết kế EduSubmit

1. **Màn hình cần trường nào?** Danh sách sinh viên cần `id`, `title`, `isOpen`; bảng giảng viên cần `id`, `title`, `dueDate`, `submissionCount`. Bài tập BT1 bổ sung `maxPoints`.
2. **Kiểu dữ liệu và quan hệ?** `Assignment` giữ thông tin bài tập cùng danh sách `Submission`; mỗi bài có nhiều lượt nộp.
3. **Điểm vào?** `POST /graphql` nhận JSON có khóa `query`; truy vấn gốc của bản thực hành là `assignments`.
4. **Resolver làm gì?** Các trường thông thường lấy thuộc tính; `dueDate` chuyển thành `yyyy-MM-dd`; `submissionCount` được tính từ danh sách lượt nộp.
5. **Xử lý lỗi thế nào?** Truy vấn rỗng, sai hình dạng hoặc chứa trường không hỗ trợ trả HTTP 400 với `errors`; truy vấn hợp lệ trả HTTP 200 với `data`.

`Dictionary<string, object?>` tạo ra từng đối tượng JSON chỉ với các trường được yêu cầu, theo đúng thứ tự chọn. Client dùng `JsonElement` vì hình dạng `data` thay đổi giữa các truy vấn, nên không cần một DTO cố định cho từng màn hình. Client luôn kiểm tra status code và đọc `errors` trước khi sử dụng `data`.

## Lý thuyết: REST và GraphQL

### Hạn chế REST

- **Over-fetching (nhận thừa):** màn hình danh sách chỉ cần mã, tên và trạng thái mở, nhưng `GET /api/assignments` còn trả mô tả, hạn nộp và toàn bộ lượt nộp.
- **Under-fetching (nhận thiếu):** một endpoint danh sách không đủ dữ liệu cho bảng điều khiển cần thông tin bài tập cùng số lượt nộp; client phải gọi thêm endpoint hoặc tự kết hợp dữ liệu.
- **Endpoint bloat (phình endpoint):** khi mỗi màn hình có hình dạng dữ liệu khác nhau, API dễ phát sinh các endpoint gần trùng lặp như danh sách gọn, danh sách đầy đủ và dashboard.

### Cách GraphQL đáp ứng nhu cầu màn hình

Schema mô tả các kiểu và trường được phép hỏi; client gửi một query nêu rõ các trường; resolver lấy hoặc tính giá trị; server kiểm tra query rồi trả `data` theo đúng hình dạng được hỏi. Vì vậy cùng `POST /graphql` có thể phục vụ danh sách gọn và dashboard mà không trả mọi trường cho cả hai. Mô hình trong bài dùng `data`/`errors`; trường lạ bị từ chối thay vì trả toàn bộ dữ liệu.

SDL: dấu `!` có nghĩa giá trị không null. `[Book!]!` nghĩa danh sách không null, các phần tử trong danh sách cũng không null. `[String]!` là danh sách không null nhưng phần tử có thể null; `[String!]` là danh sách có thể null nhưng phần tử không null.

### Chọn REST hay GraphQL?

| Tiêu chí | REST có lợi thế | GraphQL có lợi thế |
|---|---|---|
| Bộ nhớ đệm | GET dễ tận dụng ETag, Cache-Control và CDN. | Cần chiến lược cache ở client/server vì truy vấn thường đi qua POST. |
| Hợp đồng / client | API công khai ổn định, dễ tài liệu hóa và tích hợp đối tác. | Nhiều màn hình/client có hình dạng dữ liệu khác nhau. |
| Lấy dữ liệu | Tốt khi mỗi thao tác là một tài nguyên cố định. | Chọn đúng trường cần nhận và lồng quan hệ trong một request. |
| Độ phức tạp | Dễ bắt đầu, phù hợp nhóm quen HTTP. | Cần schema, resolver, validation và giới hạn độ sâu/chi phí. |

EduSubmit nên giữ REST cho thao tác cốt lõi (tạo bài, nộp bài, đọc trạng thái) và dùng GraphQL cho màn hình tổng hợp như dashboard giảng viên. Bài thực hành dùng Regex làm parser tối giản để học luồng xử lý, **không** phải parser GraphQL đầy đủ hay lựa chọn production.

### Bài thảo luận chọn API

- **API công khai tra cứu môn học:** REST vì hợp đồng đơn giản, dễ tài liệu hóa và tận dụng CDN.
- **Ứng dụng di động có nhiều màn hình, mỗi màn hình ghép nhiều tài nguyên:** GraphQL giúp từng màn hình chọn trường và giảm round-trip/băng thông.
- **Tải tệp ZIP 20 MB:** REST `POST multipart` vì đây là thao tác cố định, không cần chọn trường trong payload.
- **Dashboard giảng viên tổng hợp lượt nộp, tỷ lệ chấm, sinh viên trễ:** GraphQL vì truy vấn có thể gộp dữ liệu quan hệ và chỉ lấy trường hiển thị.

Chi tiết lượt nộp cần 4 request REST nếu lấy bài tập, sinh viên, lượt nộp và kết quả ở từng endpoint; với 100 ms mỗi lượt tuần tự, tổng xấp xỉ 400 ms. Truy vấn GraphQL lồng có thể gộp thành một round-trip, xấp xỉ 100 ms (không tính thời gian xử lý phía server).

## Trả lời câu hỏi ôn tập

1. **Over-fetching và under-fetching:** ví dụ over-fetching là danh sách chỉ cần `id`, `title`, `isOpen` nhưng REST gửi thêm `description`, `dueDate`, `submissions`. Ví dụ under-fetching là màn hình dashboard cần thông tin bài tập và lượt nộp nhưng endpoint danh sách không chứa lượt nộp, buộc client gọi thêm.
2. **Luồng xử lý:** client gửi query → server đối chiếu schema → resolver cho từng trường lấy/tính dữ liệu → server ghép thành `data` hoặc trả `errors`. Resolver tương ứng bước thực thi (bước 4 trong sơ đồ 5 bước).
3. **`!` và `[Type!]!`:** `!` đánh dấu không null; `[Type!]!` là danh sách không null gồm các phần tử `Type` không null.
4. **N+1:** server lấy danh sách N bài rồi phát sinh thêm một truy vấn dữ liệu cho mỗi bài. Có thể tránh bằng batching/data loader, eager loading hoặc resolver gom truy vấn theo lô.
5. **Trường không hỗ trợ:** server trả lỗi xác thực (bản thực hành: HTTP 400 và `errors`), không gửi mọi trường để client lọc vì điều đó làm tăng băng thông, lộ dữ liệu ngoài hợp đồng và chuyển trách nhiệm kiểm tra khỏi server.
6. **Ứng dụng di động nhiều màn hình, băng thông hạn chế:** GraphQL phù hợp cho các màn hình tổng hợp/tổ hợp dữ liệu khác nhau vì client chỉ yêu cầu trường cần thiết. Nên giới hạn truy vấn và cân nhắc persisted queries; giữ REST cho thao tác cốt lõi nếu phù hợp.
7. **Bảo vệ server:** giới hạn độ sâu truy vấn; đặt query-cost/complexity budget và giới hạn số lượng/phân trang; dùng persisted/allow-listed queries và timeout/rate limit. Đồng thời áp dụng phân quyền ở resolver và giới hạn kích thước request.

## Bài tập cuối chương

- **BT1 - `maxPoints`:** đã thêm thuộc tính vào `Assignment`, dữ liệu mẫu, danh sách trường cho phép và resolver; thử trong `GraphqlSubmissionSystem/requests.http`.
- **BT2 - truy vấn lồng:** đã thêm parser selection đệ quy tối giản và resolver cho `submissions { studentCode status }`. Parser vẫn chỉ hỗ trợ cú pháp giới hạn của bài, không phải GraphQL parser đầy đủ.
- **BT3 - hiệu năng:** client gọi REST và GraphQL 10 lần, cộng body bytes và đo thời gian. Một lần chạy mẫu trên dữ liệu hiện tại: REST `6.480` byte, GraphQL `1.460` byte; thời gian phụ thuộc máy và tải nên lần chạy khác có thể cho số khác.
- **BT4 - SDL dashboard tham khảo:**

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

## Thí nghiệm phá thử

| Thao tác | Dự đoán | Kết quả | Giải thích |
|---|---|---|---|
| Hỏi `Title` thay vì `title` | 400 | 400, trường không hỗ trợ | So sánh tên trường phân biệt hoa thường (`Ordinal`). |
| Hỏi trường `score` | 400 | 400, trường không hỗ trợ | `score` không thuộc danh sách cho phép. |
| Gửi query rỗng | 400 | 400, lỗi query rỗng | Không có selection để thực thi. |
| Gửi GET tới `/graphql` | 405 | 405 Method Not Allowed | Endpoint chỉ ánh xạ POST. |
| POST JSON nhưng bỏ `Content-Type` | 415 | 415 Unsupported Media Type | ASP.NET Core không bind body JSON nếu thiếu media type phù hợp. |
| Gửi hai trường `id` giống nhau | 200 | 200, `id` chỉ xuất hiện một lần | Parser loại tên trường trùng bằng `Distinct`. |
| Hỏi `submissions { studentCode status }` lồng trong assignments | 200 | 200, mỗi bài có danh sách lượt nộp với hai trường yêu cầu | Parser BT2 đọc selection lồng và resolver tạo hình dạng con. |
| Hỏi trường con `score` trong submissions | 400 | 400, trường con không hỗ trợ | Trường được kiểm tra theo kiểu Submission. |

## Git và PR

Thư mục nguồn ban đầu chỉ có PDF, không phải Git repository và chưa cấu hình `user.name`, `user.email` hay remote. Vì vậy chưa thể tạo các commit có danh tính đúng hoặc mở PR. Sau khi đưa `Bai4` vào fork/repository lớp, tạo tối thiểu 8 commit theo các bước trong đề; tiêu đề PR mẫu: `Bai4 - MSSV - Ho ten`.
