# Bai4 - EduSubmit GraphQL - Đinh Bách Hợp - dtc245201006

Điểm cuối `POST /graphql` cho danh sách bài tập, chạy ở cổng 5000. Hai màn hình (danh sách gọn cho sinh viên, bảng điều khiển giảng viên) dùng chung một URL nhưng nhận hai hình dạng JSON khác nhau.

## Thiết kế (5 câu hỏi)

1. **Màn hình cần trường nào?** Danh sách sinh viên: `id`, `title`, `isOpen`. Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
2. **Kiểu và quan hệ?** `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`. Một Assignment có nhiều `Submission { studentCode, status }`.
3. **Điểm vào?** `Query.assignments` (không tham số trong bản giáo trình), nhận qua `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?** Các trường `id`, `title`, `description`, `isOpen`, `maxPoints` đọc thuộc tính có sẵn của record. `dueDate` định dạng `yyyy-MM-dd`. `submissionCount` là trường tính ra bằng `Submissions.Count`. Dữ liệu lấy từ `List<Assignment>` trong bộ nhớ.
5. **Lỗi và giới hạn?** Truy vấn rỗng, sai dạng, hoặc có trường không hỗ trợ → 400 + `errors`. Hợp lệ → 200 + `data`.

## Giải thích

- **Vì sao máy chủ dùng `Dictionary<string, object?>`:** hình dạng JSON trả về phụ thuộc vào trường máy khách hỏi nên không thể dùng một DTO cố định. Dictionary chỉ chứa khóa được hỏi, khóa không hỏi thì không xuất hiện trong JSON (không phải `null`).
- **Vì sao máy khách dùng `JsonElement`:** máy khách không biết trước hình dạng của `data` (mỗi truy vấn một khác), nên đọc JSON linh hoạt thay vì khai báo DTO cố định.
- **REST hay GraphQL cho EduSubmit:** dùng cả hai. REST cho thao tác cốt lõi (tạo bài tập, nộp bài, đọc trạng thái lượt nộp) vì hợp đồng rõ ràng và tận dụng được bộ nhớ đệm HTTP. GraphQL cho màn hình tổng hợp (danh sách gọn trên điện thoại, bảng điều khiển giảng viên) vì máy khách tự chọn trường, giảm dữ liệu thừa và không phải thêm URL mới cho mỗi màn hình.
- **Máy chủ vẫn giữ quyền kiểm soát hợp đồng:** máy khách chỉ chọn được trong 7 tên trường trong `SupportedAssignmentFields`, trường lạ bị từ chối ở bước kiểm tra trước khi chạm dữ liệu.

## Kết quả chạy

**B1: build**

![B1](images/b1-build.png)

**B2: GET /**

![B2](images/b2-get-root.png)

**B3: POST /graphql**

![B3](images/b3-post-graphql.png)

**B4: trường lạ trả 400**

![B4](images/b4.png)

**B5: hai hình dạng JSON từ một URL**

![B5-1](images/b5-1.png)

![B5-2](images/b5-2.png)

**B6: máy khách gửi 2 màn hình và 1 truy vấn lỗi**

![B6-1](images/b6-1.png)

![B6-2](images/b6-2.png)

**B7: đo kích thước phản hồi màn hình danh sách**

| Cách gọi                                    | Kích thước |
| ------------------------------------------- | ---------- |
| REST `GET /api/assignments` (đủ mọi trường) | 636 byte   |
| GraphQL `POST /graphql` (id, title, isOpen) | 189 byte   |

GraphQL nhẹ hơn REST khoảng 70%. Số byte lệch vài byte so với slide vì dữ liệu mẫu có thêm `maxPoints`.

![B7](images/b7.png)

**BT1: thêm trường `maxPoints`** (ca 4 trong `requests.http`)

![BT1](images/b8-ca4.png)

## Phá thử

| Thao tác                          | Dự đoán của em               | Kết quả thật                            | Giải thích                                                 |
| --------------------------------- | ---------------------------- | --------------------------------------- | ---------------------------------------------------------- |
| `{ assignments { Title } }`       | 400, báo trường không hỗ trợ | 400 "Truong khong ho tro: Title."       | Tên trường phân biệt hoa thường (so sánh Ordinal)          |
| POST thiếu header `Content-Type`  | 415                          | 415 Unsupported Media Type              | Model binding cần `application/json` (như Bài 2)           |
| `GET /graphql?query=...`          | 405                          | 405 Method Not Allowed                  | Điểm cuối chỉ ánh xạ `MapPost`                             |
| Thân `{ "q": "..." }`             | 400                          | 400 "Truy van GraphQL khong duoc rong." | Sai tên khóa nên `Query = null`, rơi vào nấc kiểm tra rỗng |
| `{ assignments { id id title } }` | 200, `id` xuất hiện 2 lần    | 200, `id` chỉ một lần                   | `Distinct` bỏ trường trùng                                 |

![Ca 7](images/b8-ca7.png)

![Ca 8](images/b8-ca8.png)

![Ca 9](images/b8-ca9.png)

![Ca 10](images/b8-ca10.png)

![Ca 11](images/b8-ca11.png)
