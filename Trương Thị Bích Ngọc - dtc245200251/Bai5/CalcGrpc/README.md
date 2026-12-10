# CalcGrpc - Bai 5 (gRPC trong .NET 10)

## 1. Cach chay hai tien trinh

- Terminal 1 (May chu): `dotnet run --project src/CalcGrpcService --urls http://localhost:5200`
- Terminal 2 (May khach): `dotnet run --project src/CalcGrpcClient -- http://localhost:5200`

## 2. Bang pha thu CalcGrpc (du doan truoc, chay sau)

| Thao tac                                      | Du doan                                   | Ket qua that                                      | Giai thich                        |
| --------------------------------------------- | ----------------------------------------- | ------------------------------------------------- | --------------------------------- |
| Mo `http://localhost:5200` bang trinh duyet   | Loi giao thuc do goi HTTP/1.1             | `400 "HTTP/1.x request ... HTTP/2 only endpoint"` | May chu chi noi HTTP/2            |
| Xoa khoi `"Kestrel"` trong `appsettings.json` | Loi giao thuc HTTP/1.1 khi khong dung TLS | `Internal ... HTTP_1_1_REQUIRED`                  | Khong TLS phai ep Http2           |
| Tat may chu roi chay may khach                | Loi khong ket noi duoc                    | `Unavailable "Error connecting to subchannel."`   | May chu khong bat may             |
| Doi `rpc Add` thanh `Cong` o may chu          | Loi bien dich do lech hop dong            | Loi build `CS0115` no suitable method found       | Lech hop dong lo ra luc bien dich |

## 3. Luyen tap mo rong (Slide 45-46)

- `Sqrt(16) = 4`, `Sqrt(-4) -> InvalidArgument - So am khong co can bac hai.`
- `Countdown(5)` voi deadline 2.5 s: nhan 3 phan tu (`5, 4, 3`) roi `DeadlineExceeded`.
- Du doan ma trang thai (Cau C):
  1. Chua override: `Unimplemented`
  2. Huy sau 100 ms: `Cancelled` (nhan 1 phan tu)
  3. Nem `Exception` thuong: `Unknown` (Detail chung chung)
  4. May chu tat: `Unavailable`
