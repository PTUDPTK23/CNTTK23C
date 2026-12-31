# Bài 4: Thực hành REST và GraphQL (BookGraphql)

## 1. Kết quả chạy
![Kết quả chạy BookGraphql Client](Docs/Screenshot%20(1423).png)

## 2. Thí nghiệm "Phá thử BookGraphql"

| Thao tác | Dự đoán của em | Kết quả thật (đã chạy) | Giải thích |
| :--- | :--- | :--- | :--- |
| Truy vấn `{ books { Title } }` | Lỗi 400 do viết hoa chữ T | `400 "Truong khong ho tro: Title"` | Tên trường phân biệt hoa thường (Ordinal) |
| `{ book(id: 3) { title } }` | Lỗi 400 vì chưa hỗ trợ tham số | `400 "Truy van can co dang..."` | Bản tối giản chưa có argument |
| Thân `{ "query": "" }` | Lỗi 400 do chuỗi truy vấn rỗng | `400 "khong duoc rong"` | Nấc 1 của ExecuteQuery |
| `GET /graphql` | Lỗi 405 sai phương thức HTTP | `405 Method Not Allowed` | Chỉ ánh xạ MapPost |
| Bỏ header `Content-Type` | Lỗi 415 không đọc được JSON | `415 Unsupported Media Type` | Model binding cần application/json (như Bài 2) |
| Tắt máy chủ rồi chạy máy khách | Lỗi kết nối từ phía Client | `HttpRequestException: Connection refused` | Hai tiến trình độc lập (Bài 1) |