# Bài 5 - gRPC

## Phá thử CalcGrpc

| Thao tác                                  | Dự đoán | Kết quả thật                                                                                  | Giải thích                                                                                       |
| ----------------------------------------- | ------- | --------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------ |
| Mở http://localhost:5200 bằng trình duyệt |         | Trình duyệt hiện: "An HTTP/1.x request was sent to an HTTP/2 only endpoint."                  | Máy chủ chỉ nói HTTP/2, trình duyệt gửi HTTP/1.1                                                 |
| Xóa khối "Kestrel" trong appsettings.json |         | `RpcException StatusCode=Internal`, HTTP/2 error code `HTTP_1_1_REQUIRED`                     | Chạy http:// không có TLS thì Kestrel mặc định không nhận HTTP/2, phải ép `"Protocols": "Http2"` |
| Tắt máy chủ rồi chạy máy khách            |         | `RpcException StatusCode=Unavailable`, Error connecting to subchannel (SocketException 10061) | Máy chủ không chạy nên không ai nhận kết nối                                                     |
| Đổi `rpc Add` thành `rpc Cong` ở .proto   |         | `error CS0115: ... Add ... no suitable method found to override`, build failed                | Hợp đồng và lớp dịch vụ lệch nhau, lỗi lộ ra lúc biên dịch                                       |

![Trình duyệt 5200](images/phan2phathu0.png)
![Xóa Kestrel](images/phan2phathu1.png)
![Tắt máy chủ](images/phan2phathu2.png)
![Đổi Add thành Cong](images/phan2phathu3.png)
