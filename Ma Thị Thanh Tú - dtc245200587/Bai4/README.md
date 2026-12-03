# Bài 4 – REST và GraphQL

> Họ tên: Ma Thị Thanh Tú  |  MSSV: DTC245200587

Gồm 2 dự án .NET 10 (ASP.NET Core minimal API):

- [`BookGraphql`](BookGraphql/) – Phần 2, luyện tập (cổng 5200). Minh chứng chạy thật nằm ngay trong README này.
- [`GraphqlSubmissionSystem`](GraphqlSubmissionSystem/) – Phần 3, EduSubmit GraphQL (cổng 5000). Minh chứng chạy thật nằm ngay trong README này.

Cách chạy từng dự án nằm ở đầu mỗi phần bên dưới.

---

# PHẦN 2 – BookGraphql (luyện tập, cổng 5200)

Dự án: [`BookGraphql`](BookGraphql/) – `src/BookGraphql.Api` (máy chủ, `POST /graphql`) và `src/BookGraphql.Client` (máy khách 3 truy vấn). Kết quả chạy thật nằm ngay bên dưới.

```powershell
cd BookGraphql
dotnet build
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200     # Terminal 1
dotnet run --project src/BookGraphql.Client -- http://localhost:5200      # Terminal 2
```

### B1 – Build 0 lỗi
![BookGraphql - B1 – Build 0 lỗi](images/book_01.png)

### B3, B7 – `GET /` và các truy vấn hợp lệ / lỗi (`requests.http`, 9 ca)
![BookGraphql - B3, B7 – `GET /` và các truy vấn hợp lệ / lỗi (`requests.http`, 9 ca)](images/book_02.png)
![BookGraphql - B3, B7 – `GET /` và các truy vấn hợp lệ / lỗi (`requests.http`, 9 ca)](images/book_03.png)

### B7 – Máy khách: ba truy vấn, ba kết quả từ một URL
![BookGraphql - B7 – Máy khách: ba truy vấn, ba kết quả từ một URL](images/book_04.png)
![BookGraphql - B7 – Máy khách: ba truy vấn, ba kết quả từ một URL](images/book_05.png)
![BookGraphql - B7 – Máy khách: ba truy vấn, ba kết quả từ một URL](images/book_06.png)

### Bảng phá thử BookGraphql (5 dòng, kết quả đã chạy thật)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ books { Title } }` (ca 6) | 400, sai tên trường | **400** `"Truong khong ho tro: Title. ..."` | Tên trường phân biệt hoa thường (`Ordinal`). |
| `{ book(id: 3) { title } }` (ca 7) | Trả cuốn số 3 | **400** `"Truy van can co dang..."` | Bản tối giản chưa có argument; Regex chỉ tìm `books { }`. |
| Thân `{ "query": "" }` (ca 5) | 400 | **400** `"khong duoc rong"` | Nấc 1 của `ExecuteQuery`. |
| `GET /graphql` (ca 8) | Trả dữ liệu | **405** Method Not Allowed | Chỉ ánh xạ `MapPost`. |
| Bỏ header Content-Type (ca 9) | Lỗi | **415** Unsupported Media Type | Model binding cần `application/json` (như Bài 2). |
| Tắt máy chủ rồi chạy máy khách | Lỗi kết nối | `Khong ket noi duoc may chu ...: actively refused` | Hai tiến trình độc lập (Bài 1); máy khách bắt `HttpRequestException` nên không sập. |

![BookGraphql - Bảng phá thử BookGraphql (5 dòng, kết quả đã chạy thật)](images/book_07.png)
![BookGraphql - Bảng phá thử BookGraphql (5 dòng, kết quả đã chạy thật)](images/book_08.png)

### Lược đồ SDL ↔ record C#

```graphql
type Book { id: ID!  title: String!  author: String!  year: Int  genre: String }
type Query { books: [Book!]! }
```
```csharp
record Book(int Id, string Title, string Author, int Year, string Genre);   // id↔Id, title↔Title, ...
// books: [Book!]!  ↔  List<Book> books
```

### Bốn nấc của `ExecuteQuery`
1. Rỗng? → 400 `"khong duoc rong"`.
2. Đúng dạng `books { }`? → 400 `"can co dang..."` (nấc **Phân tích**).
3. Trường có trong lược đồ? → 400 `"Truong khong ho tro"` (nấc **Kiểm tra**).
4. `ShapeBook` định hình từng cuốn → 200 `{ data: { books } }` (nấc **Thực thi**).

### Luyện tập PI 4.2 – truy vấn cho 3 màn hình (làm trên giấy, không cần cài đặt)

```graphql
# A – Kệ sách Web (argument viết thẳng)
query { books(genre: "Web") { title } }

# B – Chi tiết sách (variable);  variables: { "id": "3" }
query ChiTiet($id: ID!) { book(id: $id) { title author year } }

# C – Nút "Thêm sách" (mutation)
mutation { addBook(title: "Clean Architecture", author: "Robert C. Martin") { id title } }
```

> Ghi chú: các truy vấn A–C cần lược đồ mở rộng (argument, mutation) nên **không chạy** trên bản BookGraphql tối giản; theo giáo trình đây là bài luyện viết cú pháp trên giấy.

---

# PHẦN 3 – EduSubmit GraphQL (cổng 5000)


Dự án EduSubmit: `src/Submission.GraphqlApi` (máy chủ: `POST /graphql`, `GET /api/assignments` để so sánh REST, `GET /`), `src/Submission.GraphqlClient` (máy khách), `requests.http` (13 ca).

```powershell
cd GraphqlSubmissionSystem
dotnet build
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000     # Terminal 1
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000      # Terminal 2
```

## 1. Kết quả chạy (tiêu chí 1)

### Bước 1 – Build 0 lỗi
![EduSubmit - Bước 1 – Build 0 lỗi](images/edu_09.png)

### Bước 2–5 – Máy chủ trả 2 hình dạng JSON từ cùng một `/graphql`
Truy vấn gọn cho sinh viên (`id title isOpen`) và bảng điều khiển giảng viên (`id title dueDate submissionCount`):

![EduSubmit - Bước 2–5 – Máy chủ trả 2 hình dạng JSON từ cùng một `/graphql`](images/edu_10.png)

Trường lạ (`score`), truy vấn rỗng, sai hoa thường (`Title`) đều trả **400** kèm `errors`:

![EduSubmit - Bước 2–5 – Máy chủ trả 2 hình dạng JSON từ cùng một `/graphql`](images/edu_11.png)

### Bước 6 – Máy khách: 2 màn hình + 1 truy vấn lỗi
![EduSubmit - Bước 6 – Máy khách: 2 màn hình + 1 truy vấn lỗi](images/edu_12.png)

### BT1 (`maxPoints`) và Bước 7 – đo byte REST so với GraphQL
![EduSubmit - BT1 (`maxPoints`) và Bước 7 – đo byte REST so với GraphQL](images/edu_13.png)

| Màn hình danh sách (3 bài tập) | Kích thước |
|---|---|
| REST `GET /api/assignments` (đủ mọi trường + mảng `submissions`) | **627 byte** |
| GraphQL `POST /graphql` (`id`, `title`, `isOpen`) | **189 byte** |

GraphQL nhẹ hơn khoảng 70%. (Giáo trình ghi 596 vs 207 byte; số lệch vì tôi thêm trường `maxPoints` cho BT1 vào dữ liệu REST, và định dạng JSON khác chút.) Khoảng cách còn lớn hơn khi có nhiều bài tập và nhiều lượt nộp.

### Máy khách không sập khi máy chủ tắt
![EduSubmit - Máy khách không sập khi máy chủ tắt](images/edu_14.png)

## 2. `requests.http` (tiêu chí 2)

13 ca, gồm đủ: `GET /`, 2 truy vấn hợp lệ, trường lạ, rỗng, sai hoa thường, thiếu Content-Type, BT1 và các ca phá thử.
Kết quả thật các ca 7–13:

![EduSubmit - 2. `requests.http` (tiêu chí 2)](images/edu_15.png)
![EduSubmit - 2. `requests.http` (tiêu chí 2)](images/edu_16.png)

## 3. Giải thích (tiêu chí 3)

### Thiết kế – 5 câu hỏi thiết kế GraphQL

1. **Trường nào?** Danh sách sinh viên: `id`, `title`, `isOpen`. Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
2. **Kiểu, quan hệ?** `Assignment { id, title, description, dueDate, isOpen, submissionCount, maxPoints }`; một `Assignment` có nhiều `Submission { studentCode, status }`.
3. **Điểm vào?** `Query.assignments` (chưa có tham số), gọi qua `POST /graphql`.
4. **Resolver?** Các trường `id`, `title`, `description`, `isOpen`, `maxPoints` đọc thẳng thuộc tính; `dueDate` định dạng `yyyy-MM-dd`; `submissionCount` được tính bằng `Submissions.Count`.
5. **Lỗi?** Truy vấn rỗng, sai dạng, trường không hỗ trợ → **400** + `errors`. Hợp lệ → **200** + `data`.

### Vì sao dùng `Dictionary<string, object?>` ở máy chủ?
Mỗi truy vấn đòi một tập trường khác nhau, nên không thể dùng một DTO cố định. `ShapeAssignment` tạo từ điển chỉ chứa các khóa được hỏi. Khóa nào có trong từ điển thì xuất hiện trong JSON, còn trường không được hỏi thì không có khóa (không phải `null`). Nhờ đó cùng một endpoint trả được nhiều hình dạng JSON.

### Vì sao dùng `JsonElement?` ở máy khách?
Hình dạng `data` do chính truy vấn quyết định, nên máy khách không có DTO cố định để giải tuần tự hóa. `JsonElement` giữ nguyên cây JSON, máy khách đọc linh hoạt (hoặc in ra) mà không cần khai báo lớp cho từng truy vấn. Máy khách cũng kiểm tra `IsSuccessStatusCode` trước; nếu 400 thì in `errors` và dừng, không đọc `data`.

### Hai điểm khác so với BookGraphql
- Bộ thực thi nằm trong **lớp riêng** `SimpleGraphqlExecutor.cs`, tạo một lần và dùng lại cho mọi yêu cầu.
- Có **trường tính ra** `submissionCount` (đếm danh sách lượt nộp) mà dữ liệu gốc không có sẵn.

### Phát hiện khi chạy thật
`GraphqlResponse.HasErrors` là thuộc tính public nên nếu không có `[JsonIgnore]` thì JSON sẽ lộ thêm khóa `hasErrors`, vốn không thuộc chuẩn GraphQL. Đã thêm `[JsonIgnore]` (xem `data`/`errors` ở các kết quả trên, không có `hasErrors`).

### REST hay GraphQL cho EduSubmit?
**Dùng cả hai, không bỏ REST.**
- REST (Bài 2) giữ cho các thao tác cốt lõi: nộp bài, tạo bài tập, chấm điểm. Chúng cần phương thức HTTP rõ nghĩa, mã trạng thái và có thể đệm HTTP.
- GraphQL thêm cho các màn hình **đọc tổng hợp**: danh sách gọn cho điện thoại (2–3 trường) và bảng điều khiển giảng viên (4–5 trường, có `submissionCount`). Máy khách tự chọn trường nên không thừa, không thiếu, chỉ cần một URL; số đo thật 627 → 189 byte.
- Hệ thống thật nên dùng thư viện GraphQL đúng chuẩn (Hot Chocolate, GraphQL .NET). Bản học tập chỉ dùng Regex nên bỏ qua `banana { }` và chưa hiểu truy vấn lồng hay argument (xem ca 9 và 13).

## 4. Phá thử (tiêu chí 4)

| # | Thao tác (`requests.http`) | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|---|
| 1 | `{ assignments { Title } }` (ca 6) | 400, `Title` không hợp lệ | **400** `"Truong khong ho tro: Title."` | So khớp phân biệt hoa thường (`StringComparer.Ordinal`); lược đồ chỉ có `title`. |
| 2 | `{ assignments { title submissions { status } } }` (ca 9) | Trả `status` lồng nhau | **400** `"Truy van can co dang: ..."` | Regex `[A-Za-z\s]+?` không khớp dấu `{ }` lồng; chưa hỗ trợ truy vấn lồng (BT2 sẽ cần parser đệ quy). |
| 3 | `{ assignments { id id title } }` (ca 10) | Có thể lỗi hoặc `id` hai lần | **200**, `id` chỉ xuất hiện một lần | `.Distinct()` loại trường trùng; khóa từ điển là duy nhất. |
| 4 | `{ banana { id } assignments { id } }` (ca 13) | 400 vì `banana` lạ | **200**, bỏ qua `banana` | Regex chỉ tìm `assignments { }`, phần còn lại bị bỏ qua. Đây là lý do cần thư viện thật kiểm tra theo lược đồ. |
| 5 | `POST /graphql` thiếu Content-Type (ca 7) | Lỗi | **415** Unsupported Media Type | Framework không biết cách đọc thân yêu cầu như JSON (như Bài 2). |
| 6 | `GET /graphql?query=...` (ca 11) | Trả dữ liệu | **405** Method Not Allowed | Chỉ ánh xạ `MapPost("/graphql")`. |
| 7 | Thân `{"q": "..."}` (ca 12) | Lỗi sai khóa | **400** `"khong duoc rong"` | Sai tên khóa nên `Query = null`, bị nấc 1 chặn. |
| 8 | `{ assignment(id: 1) { title } }` (ca 14) | Trả bài tập số 1 | **400** `"Truy van can co dang: query { assignments { id title } }."` | Chưa hỗ trợ argument; Regex chỉ tìm `assignments { }` (cần parser thật, xem BT2). |

## 5. Bài tập cuối chương

- **BT1 (đã làm)**: thêm `maxPoints` vào record, dữ liệu mẫu, `SupportedAssignmentFields` và `switch`. Truy vấn `id title maxPoints` đã chạy (kết quả BT1 ở mục 1, ca 8).
- **BT4 – lược đồ SDL bảng điều khiển giảng viên** (thiết kế, không cài đặt):

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  submissionCount: Int!
  gradedRate: Float!            # tỉ lệ đã chấm 0..1
  lateStudents: [Student!]!     # sinh viên trễ hạn
}
type Student { code: String!  fullName: String! }
type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```

Màn hình chỉ gọi **một** truy vấn:

```graphql
query { dashboard(courseId: "PTUDPT") {
  title submissionCount gradedRate
  lateStudents { code fullName } } }
```

