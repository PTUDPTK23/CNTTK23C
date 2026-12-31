# Bai 5 - Giao tiep giua cac dich vu voi gRPC

## 1. Gioi thieu
Bai tap hien thuc hai ung dung .NET/gRPC:
- `CalcGrpc`: cac phep tinh unary va bang cuu chuong server streaming.
- `GrpcSubmissionSystem`: REST API nhan bai nop, dich vu cham gRPC va lich su bai nop trong bo nho.

## 2. Cong nghe
- C#, ASP.NET Core Minimal API
- gRPC, HTTP/2, Protocol Buffers
- Grpc.AspNetCore, Grpc.Net.Client, Google.Protobuf, Grpc.Tools
- .NET 10

## 3. Cau truc
```text
Bai5/
├── CalcGrpc/
│   ├── CalcGrpc.sln
│   └── src/
│       ├── CalcGrpcService/
│       └── CalcGrpcClient/
├── GrpcSubmissionSystem/
│   ├── GrpcSubmissionSystem.slnx
│   ├── requests.http
│   └── src/
│       ├── Grading.GrpcService/
│       ├── Submission.GrpcApi/
│       └── Submission.GrpcClient/
└── README.md
```

## 4. Cai dat va build
```powershell
dotnet restore CalcGrpc\CalcGrpc.sln
dotnet build CalcGrpc\CalcGrpc.sln
dotnet restore GrpcSubmissionSystem\GrpcSubmissionSystem.slnx
dotnet build GrpcSubmissionSystem\GrpcSubmissionSystem.slnx
```

## 5. Chay CalcGrpc
```powershell
dotnet run --project CalcGrpc\src\CalcGrpcService\CalcGrpcService.csproj
dotnet run --project CalcGrpc\src\CalcGrpcClient\CalcGrpcClient.csproj
```
May chu HTTP/2 chi o `http://localhost:5200`.

## 6. Chay EduSubmit
```powershell
dotnet run --project GrpcSubmissionSystem\src\Grading.GrpcService\Grading.GrpcService.csproj
dotnet run --project GrpcSubmissionSystem\src\Submission.GrpcApi\Submission.GrpcApi.csproj
dotnet run --project GrpcSubmissionSystem\src\Submission.GrpcClient\Submission.GrpcClient.csproj
```

## 7. Cong dich vu
- CalcGrpc: 5200
- Grading.GrpcService: 5101
- Submission.GrpcApi: 5000

## 8. Ket qua kiem thu thuc te
Ngay 10/12/2026 da kiem tra:
- Ca hai solution build thanh cong, 0 warning va 0 error.
- `CalcGrpc` tra dung Add=30, Subtract=7, Multiply=56, Divide=25.
- `Divide(10,0)` tra `InvalidArgument`.
- Streaming deadline tra `DeadlineExceeded`; CancellationToken tra `Cancelled`.
- MultiplicationTable(7) tra du 10 dong; number=10 tra `InvalidArgument`.
- Truy cap HTTP/1.x tai port 5200 tra `400 Bad Request` voi loi endpoint chi ho tro HTTP/2.
- REST port 5000 tra `200 OK` cho bai hop le, `400` cho thieu answerText va JSON sai dinh dang.
- Tat Grading.GrpcService roi POST port 5000 tra `503 Service Unavailable`.
- Direct gRPC client tinh dung frame Protobuf request 79 byte va response 84 byte.
- REST `GET /api/submissions/SV001/history` va direct client cung tra lich su sau khi service cham bai.

## 9. Hinh anh minh chung
Chua co hinh anh vi task chua yeu cau chuong trinh chup tu dong; nguoi dung co the luu hinh vao thu muc `screenshots/`.

## 10. Năm cau hoi thiet ke
1. **Ranh gioi:** `Submission.GrpcApi` goi `Grading.GrpcService` bang gRPC vi day la phuong thuc lien lac noi bo co hop dong `.proto`, nho, co loi va deadline ro rang. API phai cho ket qua vi REST POST can tra score va feedback cho nguoi dung.
2. **Thu tuc:** `GradeSubmission` dung unary vi moi bai nop la mot yeu cau mot phan hoi duy nhat.
3. **Thong diep:** Request gom submission ID, assignment ID, student ID va noi dung; reply gom submission ID, score, feedback va ten grader. So thu tu truong trong Protocol Buffers la ma biet mang binary; khong nen thay doi sau khi da co contract.
4. **Loi va thoi gian:** Deadline 3 giay ngan chan request treo; neu dich vu khong phan hoi thi API tra 503 thay vi HTTP 500 va hien thi tinh trang loi noi bo.
5. **Ket noi:** `GrpcChannel` tai su dung ket noi HTTP/2; `GradingUrl` cau hinh endpoint va client duoc dang ky Singleton trong DI de khong tao channel moi cho moi request.

## 11. Server va Client
- `GrpcServices="Server"` yeu cau Grpc.Tools sinh lop base va ma dang ky server.
- `GrpcServices="Client"` yeu cau sinh lop client stub.
- `Submission.GrpcApi` can goi Grading.GrpcService nen phai sinh client stub du va no van la REST API ben ngoai.
- Cac project dung cung `.proto` de dam bao ten RPC, lop, truong va type gioi han duoc dong bo.

## 12. JSON va Protobuf
| Truong hop | JSON | Protobuf |
|---|---:|---:|
| Mot request | 134 B | 79 B |
| 100 lan | 53.584 B | 43.500 B |
| Thoi gian | 24-78 ms | 62-68 ms |

Protobuf nho hon vi khong truyen ten truong, thay vao do dung ma truong va encoding nho gon. Khung HTTP/2/gRPC chiem it byte va lam khong the ket luan Protobuf luon nhanh hon REST dua tren kich thuoc don gian. Loi the ro hon tren mang that, du lieu lon, goi song song va streaming.

## 13. Bang pha thu
| Thao tac | Du doan | Ket qua thuc te | Giai thich |
|---|---|---|---|
| Tat Grading.GrpcService roi POST 5000 | HTTP 503 sau deadline hoac ket noi bi tu choi | HTTP 503 | API tra loi dich vu noi bo thay vi HTTP 500 |
| Doi GradingUrl sai cong | HTTP 503, detail loi ket noi | Chua chay | API khong transform thanh 500 |
| POST thieu answerText | HTTP 400 | HTTP 400 | API kiem tra truoc khi goi gRPC |
| Xoa cau hinh HTTP/2 | May chu khong nhan HTTP/2 dung cach | Chua chay | gRPC yeu cau HTTP/2 |
| Doi so thu tu truong proto | Hai ben co the khong giai ma dung | Chua chay | Contract biet truong ma so |
| Goi MultiplicationTable number=10 | InvalidArgument | InvalidArgument | So nam ngoai khoang 1-9 bi tu choi |

## 14. requests.http
Mo file `GrpcSubmissionSystem\requests.http` va chay tu tren VS Code. Co 7 ca HTTP kem ghi chu kiem tra dich vu 5101 bi tat.
