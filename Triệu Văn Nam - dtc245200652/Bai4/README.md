# Bài 4: REST và GraphQL – BookGraphql & EduSubmit (`GraphqlSubmissionSystem`)

- **Sinh viên:** Triệu Văn Nam – `dtc245200652`
- **Lớp:** CNTT K23C
- **Pull Request:** `Bai4 - dtc245200652 - Triệu Văn Nam`

## Cấu trúc bài nộp

| Phần | Thư mục | Cổng | Tài liệu chi tiết |
|---|---|---|---|
| Phần 2 · BookGraphql | [`BookGraphql/`](./BookGraphql/) | `5200` | [`BookGraphql/README.md`](./BookGraphql/README.md) · [`requests.http`](./BookGraphql/requests.http) |
| Phần 3 · EduSubmit GraphQL | [`GraphqlSubmissionSystem/`](./GraphqlSubmissionSystem/) | `5000` | [`GraphqlSubmissionSystem/README.md`](./GraphqlSubmissionSystem/README.md) · [`requests.http`](./GraphqlSubmissionSystem/requests.http) |

## Lệnh build & chạy nhanh

### 1. BookGraphql
```powershell
cd BookGraphql
dotnet build
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200
# Terminal khác:
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

### 2. EduSubmit (`GraphqlSubmissionSystem`)
```powershell
cd GraphqlSubmissionSystem
dotnet build
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
# Terminal khác:
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

## Tóm tắt kết quả nổi bật

- Cả 2 solution đều build **0 Error(s), 0 Warning(s)** trên **.NET 10**, không dùng gói NuGet GraphQL ngoài, không theo dõi thư mục `bin/` và `obj/`.
- **BookGraphql**: trả đúng JSON cho truy vấn rút gọn (`id`, `title`) và đầy đủ (`id`, `title`, `author`, `year`, `genre`); từ chối trường lạ `price` với mã `400`; hoàn thành 6 ca phá thử có dự đoán trước.
- **EduSubmit (`GraphqlSubmissionSystem`)**: cùng điểm cuối `POST /graphql` phục vụ màn hình sinh viên (`id`, `title`, `isOpen`), bảng điều khiển giảng viên (`id`, `title`, `dueDate`, `submissionCount`), và **BT1** (`maxPoints`). So sánh kích thước thực tế: `GET /api/assignments` (634 byte) vs `POST /graphql` (189 byte — giảm **70.2%**); **BT3** 10 lần gọi: `6340 byte / 3.88 ms` (REST) vs `1460 byte / 3.22 ms` (GraphQL); hoàn thành đủ 8 ca phá thử và **BT4** (lược đồ SDL bảng điều khiển giảng viên).
