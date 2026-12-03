# EduSubmit — GraphQL Submission System

Bài thực hành REST/GraphQL theo phạm vi Slide 50–60, dùng .NET Minimal API, không dùng thư viện GraphQL bên ngoài. Solution tên `GraphqlSubmissionSystem.sln`; API là `Submission.GraphqlApi` (cổng `5000`), client là `Submission.GraphqlClient`. Một số slide gọi ngắn là `EduSubmit`; đây là cùng bài và cùng thư mục.

> Đối chiếu PDF: tệp `Bai4_REST-va-GraphQL.pdf` nằm ngoài workspace, trong `Downloads`; vì vậy không thể đối chiếu nguyên văn slide hoặc ảnh quy định nộp bài. Phần dưới bám theo các yêu cầu Slide 50–60 được cung cấp. Bộ dữ liệu mẫu cụ thể được khai báo trong API để có thể chạy và kiểm thử độc lập.

## Cấu trúc và chạy

```text
EduSubmit/
├── GraphqlSubmissionSystem.sln
├── Submission.GraphqlApi/
│   ├── Program.cs
│   └── SimpleGraphqlExecutor.cs
├── Submission.GraphqlClient/
│   └── Program.cs
└── requests.http
```

Yêu cầu .NET 10 SDK. Tại thư mục `EduSubmit`:

```powershell
dotnet build GraphqlSubmissionSystem.sln
dotnet run --project Submission.GraphqlApi
```

Trong terminal thứ hai:

```powershell
dotnet run --project Submission.GraphqlClient
```

API cung cấp `GET /`, `GET /api/assignments` để đối chiếu REST và `POST /graphql`. `GET /` trả metadata dịch vụ. Executor được tạo duy nhất một lần và dùng chung bởi route GraphQL.

## Mô hình dữ liệu và executor

`Assignment` gồm `id`, `title`, `description`, `dueDate`, `isOpen` và danh sách `Submissions`; `Submission` là record riêng. Ba assignment mẫu là `Bai tap REST API`, `Bai tap SignalR`, `Bai tap GraphQL`; có bài đang mở/đã đóng và số submissions khác nhau.

`SimpleGraphqlExecutor.Execute` kiểm tra theo thứ tự: query rỗng → cấu trúc root `assignments { ... }` → trường hợp lệ trong `id`, `title`, `description`, `dueDate`, `isOpen`, `submissionCount`. Lỗi trả HTTP 400 với mảng `errors`; thành công trả HTTP 200 với `data`. `ShapeAssignment` định hình từng trường; `dueDate` có dạng `yyyy-MM-dd`, `submissionCount` được tính từ `assignment.Submissions.Count`. Tên trường GraphQL phân biệt chữ hoa/chữ thường.

Executor hỗ trợ có chủ ý một tập con nhỏ để thực hành, không thực thi đầy đủ GraphQL (không hỗ trợ arguments, nested selection, variables, alias hay mutation). `id id` hợp lệ: các field trùng được gộp thành một khóa trong JSON.

### Tám bước thực hiện (Slide 53–60)

1. Tạo solution `GraphqlSubmissionSystem` cùng API `Submission.GraphqlApi` và client `Submission.GraphqlClient`.
2. Định nghĩa record `Assignment` và `Submission`.
3. Khởi tạo ba bài tập mẫu; tạo một `SimpleGraphqlExecutor` dùng chung trong route `POST /graphql`.
4. Cài `Execute` với ba nấc kiểm tra query rỗng, cấu trúc và field hợp lệ.
5. Cài `ShapeAssignment`, format `dueDate` và tính `submissionCount`.
6. Client gửi query danh sách sinh viên và dashboard giảng viên qua `HttpClient`, đọc body bằng `JsonElement`.
7. Client gửi query `score` để in `errors`, đồng thời đo byte REST/GraphQL cho danh sách.
8. Dùng [requests.http](./requests.http) chạy đủ tám ca phá thử và ghi kết quả ở bảng bên dưới.

## 5 câu hỏi thiết kế (Slide 52)

| Câu hỏi thiết kế | Trả lời cho EduSubmit |
|---|---|
| 1. Hệ thống quản lý những thực thể nào? | Bài tập (`Assignment`) và bài nộp của sinh viên (`Submission`); bài tập có nhiều bài nộp. |
| 2. Thông tin nào cần hiển thị? | Danh sách sinh viên cần `id`, `title`, `isOpen`; dashboard giảng viên cần `dueDate`, `submissionCount`; REST mẫu trả đầy đủ các thuộc tính bài tập và submissions. |
| 3. Ai sử dụng và có màn hình nào? | Sinh viên xem danh sách bài tập; giảng viên theo dõi hạn nộp và số bài đã nộp. |
| 4. Có cần thay đổi dữ liệu trong phạm vi bài này không? | Các bước 50–60 tập trung truy vấn/định hình dữ liệu. Bài tập này không thêm mutation hoặc ghi bài nộp; không giả lập chức năng chưa được yêu cầu. |
| 5. Chọn REST hay GraphQL và vì sao? | REST phù hợp API nội bộ đơn giản, ổn định, cần cache và luôn cần payload đầy đủ. GraphQL phù hợp giao diện khác nhau cần tập trường khác nhau và giảm over-fetching; đổi lại cần validation, giới hạn query và quản trị phức tạp hơn. |

### Vì sao dùng `Dictionary` và `JsonElement`?

- `Dictionary<string, object?>` trong resolver cho phép chỉ tạo đúng các trường được client chọn; dùng chung một kiểu kết quả cho các selection khác nhau mà không phải tạo DTO cho mọi tổ hợp.
- `JsonElement` trong client cho phép đọc `data` hoặc `errors` theo cấu trúc JSON linh hoạt. Client kiểm tra `TryGetProperty` trước khi truy cập, nên query lỗi không làm chương trình sập.

## Kết quả chạy client và so sánh byte

Client chạy ba truy vấn: danh sách sinh viên (`id`, `title`, `isOpen`), dashboard giảng viên (`id`, `title`, `dueDate`, `submissionCount`) và query có trường `score` để đọc lỗi. Sau đó client tải REST `GET /api/assignments` (payload đầy đủ) và GraphQL chỉ với ba trường của màn hình danh sách. Nó đếm chính xác số byte của body UTF-8 nhận được và in:

```text
REST GET /api/assignments: <số byte thực tế> bytes
GraphQL (id, title, isOpen): <số byte thực tế> bytes
Tiết kiệm: <REST - GraphQL> bytes (<tỷ lệ>%)
```

Kết quả chạy thật với bộ dữ liệu trong API: REST `688` byte, GraphQL `175` byte, giảm `513` byte (`74.56%`). Đây là số byte của body UTF-8 cho payload hiện tại; đổi dữ liệu/serializer sẽ làm số đo thay đổi. Phần trăm tính bằng `(REST bytes - GraphQL bytes) / REST bytes * 100`.

Lệnh kiểm chứng bổ sung: `GET /api/assignments` phải chứa đầy đủ `description`, `dueDate`, `isOpen`, `submissions`; GraphQL danh sách chỉ trả `id`, `title`, `isOpen`. Client chạy thành công: hai query đầu HTTP 200; query `score` HTTP 400, thông báo unsupported được đọc từ `errors` mà không làm sập chương trình.

## Phá thử 8 ca (Slide 60)

Chạy API rồi mở [requests.http](./requests.http) trong VS Code có extension REST Client. Tám request phá thử được đánh số trong file; hai request kiểm soát ở đầu file kiểm tra dịch vụ/REST.

| # | Thao tác | Dự đoán | Kết quả chạy thật / Giải thích |
|---:|---|---|---|
| 1 | `{ assignments { Title } }` | HTTP 400, có `errors` | HTTP 400, báo `Title` không được hỗ trợ. Field GraphQL phân biệt hoa-thường; chỉ `title` hợp lệ. |
| 2 | `{ assignments { title submissions { status } } }` | HTTP 400, có `errors` | HTTP 400, sai cấu trúc selection đơn giản. Executor không hỗ trợ nested `submissions`. |
| 3 | `{ assignment(id: 1) { title } }` | HTTP 400, có `errors` | HTTP 400, cần root `assignments`; truy vấn đơn `assignment(id:)` nằm ngoài phạm vi executor. |
| 4 | `{ assignments { id id title } }` | HTTP 200, `data`; khóa `id` xuất hiện một lần | HTTP 200; resolver gộp tên trường lặp bằng `Distinct`, như cách field chọn trùng được nhập chung. |
| 5 | `query { banana { id } assignments { id } }` | HTTP 400, có `errors` | HTTP 400, root selection không khớp cấu trúc được hỗ trợ; `banana` không được thực thi. |
| 6 | POST hợp lệ về JSON nhưng bỏ `Content-Type` | HTTP 415 | HTTP 415; endpoint chỉ nhận JSON và từ chối request trước khi đọc body. |
| 7 | `GET /graphql?query=...` | HTTP 405 | HTTP 405; chỉ có route POST, query string không biến GET thành GraphQL request. |
| 8 | POST body `{"q":"..."}` | HTTP 400, có `errors` về query thiếu/rỗng | HTTP 400; API yêu cầu thuộc tính `query`, không dùng alias `q`. |

## Chọn REST hay GraphQL? (Slide 51, 64)

EduSubmit có thể dùng cả hai: REST đơn giản cho quản trị nội bộ hoặc tích hợp cần hợp đồng ổn định; GraphQL có lợi cho các màn hình sinh viên/giảng viên với nhu cầu trường khác nhau. Trong bài thực hành, GraphQL thể hiện rõ việc giảm dữ liệu thừa trên danh sách; một hệ thống thật cần thêm auth/authorization, phân trang, validation chuẩn, giới hạn độ phức tạp, logging và kiểm soát tương thích. Không nên xem phép đo của ba mẫu dữ liệu này là kết luận hiệu năng tổng quát.

## Nộp bài và commit

Đưa nội dung thư mục `Bai4/EduSubmit` vào PR (có thể bao gồm `.gitignore` ở cấp `Bai4`). Tên PR theo mẫu **`Bai4 - MSSV - Họ tên`**. Có thể chia thành tối thiểu 8 commit:

1. `Bai4 - B1: Tạo GraphqlSubmissionSystem và hai project`
2. `Bai4 - B2: Khai báo Assignment, Submission và dữ liệu mẫu`
3. `Bai4 - B3: Thêm GET metadata và REST assignments`
4. `Bai4 - B4: Tạo SimpleGraphqlExecutor và kiểm tra query`
5. `Bai4 - B5: Thêm ShapeAssignment và submissionCount`
6. `Bai4 - B6: Tạo client ba truy vấn bằng HttpClient`
7. `Bai4 - B7: Đo byte REST/GraphQL và xử lý errors bằng JsonElement`
8. `Bai4 - B8: Viết requests.http, README và bảng phá thử`
