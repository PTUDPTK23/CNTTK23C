# MINH CHỨNG THỰC HÀNH BÀI 4 — GRAPHQL

Tài liệu này tổng hợp đầy đủ minh chứng chạy thực tế cho cả **Phần 2 (`BookGraphql`)** và **Phần 3 (`GraphqlSubmissionSystem` — EduSubmit GraphQL)**, đối chiếu theo 5 tiêu chí chấm điểm Bài 4.

---

## 1. Minh chứng Build (0 lỗi, 0 cảnh báo)

![Kết quả dotnet build](images/01_dotnet_build.png)

Lệnh kiểm tra:
```powershell
dotnet build BookGraphql/BookGraphql.slnx
dotnet build GraphqlSubmissionSystem/GraphqlSubmissionSystem.slnx
```

Kết quả thực tế:
```text
  BookGraphql.Client -> D:\code_demo\Bai4\BookGraphql\src\BookGraphql.Client\bin\Debug\net10.0\BookGraphql.Client.dll
  BookGraphql.Api -> D:\code_demo\Bai4\BookGraphql\src\BookGraphql.Api\bin\Debug\net10.0\BookGraphql.Api.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

  Submission.GraphqlClient -> D:\code_demo\Bai4\GraphqlSubmissionSystem\src\Submission.GraphqlClient\bin\Debug\net10.0\Submission.GraphqlClient.dll
  Submission.GraphqlApi -> D:\code_demo\Bai4\GraphqlSubmissionSystem\src\Submission.GraphqlApi\bin\Debug\net10.0\Submission.GraphqlApi.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)
```

---

## 2. Minh chứng chạy Phần 2: `BookGraphql` (Cổng 5200)

![Kết quả chạy BookGraphql](images/02_bookgraphql_run.png)

### 2.1. Kiểm tra `GET http://localhost:5200/`
```json
{"service":"BookGraphqlApi","graphqlEndpoint":"/graphql"}
```

### 2.2. Kết quả chạy `BookGraphql.Client`
```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "Clean Code" },
    { "id": 4, "title": "GraphQL in Action" },
    { "id": 5, "title": "ASP.NET Core in Action" }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth", "author": "Jon Skeet", "year": 2019, "genre": "Programming" },
    { "id": 2, "title": "Designing Data-Intensive Applications", "author": "Martin Kleppmann", "year": 2017, "genre": "Architecture" },
    { "id": 3, "title": "Clean Code", "author": "Robert C. Martin", "year": 2008, "genre": "Software Engineering" },
    { "id": 4, "title": "GraphQL in Action", "author": "Samer Buna", "year": 2021, "genre": "Web" },
    { "id": 5, "title": "ASP.NET Core in Action", "author": "Andrew Lock", "year": 2023, "genre": "Web" }
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

---

## 3. Minh chứng chạy Phần 3: `GraphqlSubmissionSystem` (EduSubmit GraphQL, Cổng 5000)

![Kết quả chạy EduSubmit GraphQL](images/03_edusubmit_run.png)

### 3.1. Kiểm tra `GET http://localhost:5000/`
```json
{"service":"EduSubmit.GraphqlApi","graphqlEndpoint":"/graphql","restEndpoint":"/api/assignments"}
```

### 3.2. Kết quả chạy `Submission.GraphqlClient` (2 hình dạng + BT1 `maxPoints` + truy vấn lỗi + đo byte REST vs GraphQL)
```text
Truy van gon cho danh sach bai tap
----------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "isOpen": true },
    { "id": 2, "title": "Bai tap SignalR", "isOpen": true },
    { "id": 3, "title": "Bai tap GraphQL", "isOpen": false }
  ]
}

Truy van cho bang dieu khien giang vien
---------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "dueDate": "2026-03-15", "submissionCount": 2 },
    { "id": 2, "title": "Bai tap SignalR", "dueDate": "2026-03-22", "submissionCount": 1 },
    { "id": 3, "title": "Bai tap GraphQL", "dueDate": "2026-03-29", "submissionCount": 0 }
  ]
}

BT1: Truy van kem truong maxPoints
----------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 10 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 10 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 15 }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints.

So sanh kich thuoc phan hoi cho man hinh danh sach
--------------------------------------------------
REST    GET  /api/assignments : 658 byte (du moi truong)
GraphQL POST /graphql         : 189 byte (id, title, isOpen)
Tiet kiem                     : 71,3%
```

### 3.3. Minh chứng chạy các ca phá thử HTTP trên `http://localhost:5000/graphql`

![Kết quả chạy các ca phá thử HTTP](images/04_break_tests.png)

```text
--- Case 1: Title (case-sensitive) ---
Status: 400 | Body: {"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints."]}

--- Case 2: Nested query ---
Status: 400 | Body: {"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}

--- Case 3: Argument ---
Status: 400 | Body: {"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}

--- Case 4: Duplicate fields (id id title) ---
Status: 200 | Body: {"data":{"assignments":[{"id":1,"title":"Bai tap REST API"},{"id":2,"title":"Bai tap SignalR"},{"id":3,"title":"Bai tap GraphQL"}]},"errors":null}

--- Case 5: Empty query ---
Status: 400 | Body: {"data":null,"errors":["Truy van GraphQL khong duoc rong."]}

--- Case 6: Missing Content-Type (text/plain) ---
Status: 415 | Body:

--- Case 7: GET /graphql ---
Status: 405 | Body:

--- Case 8: Wrong JSON key q ---
Status: 400 | Body: {"data":null,"errors":["Truy van GraphQL khong duoc rong."]}
```

### 3.4. Minh chứng tắt máy chủ rồi chạy máy khách (không sập)
```text
Truy van gon cho danh sach bai tap
----------------------------------
Loi ket noi: No connection could be made because the target machine actively refused it. (localhost:5000)
```

---

## 4. Đối chiếu 5 tiêu chí chấm điểm Bài 4

| Tiêu chí | Điểm | Trạng thái | Minh chứng |
| --- | --- | --- | --- |
| **1. Chạy được** | 4 | Đạt | Build 0 lỗi; `/graphql` trả 2 hình dạng; trường lạ `score` -> `400`; có BT1 `maxPoints`; máy khách xử lý lỗi không sập. |
| **2. `requests.http`** | 2 | Đạt | `GraphqlSubmissionSystem/requests.http` có 14 ca (>= 7 ca): `GET /`, `GET /api/assignments`, 2 truy vấn hợp lệ, BT1 `maxPoints`, trường lạ, rỗng, sai hoa thường, thiếu `Content-Type`, `GET /graphql`, v.v. |
| **3. Giải thích** | 2 | Đạt | `GraphqlSubmissionSystem/README.md` có đủ 5 câu hỏi thiết kế, giải thích `Dictionary` & `JsonElement`, và phân tích chọn REST + GraphQL cho EduSubmit. |
| **4. Phá thử** | 1 | Đạt | Bảng 9 dòng (>= 4 dòng) trong `GraphqlSubmissionSystem/README.md` kèm kết quả chạy thật ở mục 3.3. |
| **5. Git & PR** | 1 | Chuẩn bị xong | Đã tạo `.gitignore` (`dotnet new gitignore`) chặn `bin/`, `obj/` ở cả 2 thư mục; người dùng tự commit theo bước và tạo PR `"Bai4 - MSSV - Họ tên"`. |
