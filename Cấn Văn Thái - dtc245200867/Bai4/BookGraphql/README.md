# BookGraphql

## Bước 1: build
![build](images/bookgraphql-build.png)
Thấy: `dotnet build` báo `Build succeeded, 0 Error(s)`.
Giải thích: tạo solution `BookGraphql` với 2 project `BookGraphql.Api` và `BookGraphql.Client`, không dùng thêm gói NuGet GraphQL.

## Bước 2-8: Kết quả chạy
![client](images/bookgraphql-client.png)
Thấy: cùng gọi `POST /graphql`, 3 truy vấn trả về 3 kết quả khác nhau (`compactQuery` 2 khóa, `fullQuery` 5 khóa, `invalidQuery` lỗi 400 cho trường `price`).
Giải thích: `ParseBookFields` tách trường, `ExecuteQuery` kiểm tra 4 nấc, `ShapeBook` chỉ giữ đúng khóa được hỏi.

## Phá thử BookGraphql
| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| `{ books { Title } }` | 400 lỗi trường | 400 `"Truong khong ho tro: Title..."` | Tên trường phân biệt hoa thường (`Ordinal`) |
| `{ book(id: 3) { title } }` | 400 sai dạng | 400 `"Truy van can co dang..."` | Bản tối giản chưa hỗ trợ argument |
| `{"query": ""}` | 400 rỗng | 400 `"Truy van GraphQL khong duoc rong."` | Bị chặn ở nấc 1 của `ExecuteQuery` |
| `GET /graphql` | 405 | 405 `Method Not Allowed` | Máy chủ chỉ ánh xạ `MapPost` |
| Bỏ header `Content-Type` | 415 | 415 `Unsupported Media Type` | Model binding JSON cần `application/json` |
