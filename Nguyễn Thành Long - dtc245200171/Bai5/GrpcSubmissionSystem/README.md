# Bai 5 - EduSubmit gRPC

## Cach chay

1. Khoi dong dich vu cham gRPC:
   `dotnet run --project src/Grading.GrpcService --urls http://localhost:5101`
2. Khoi dong REST API:
   `dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000`
3. Chay may khach gRPC truc tiep:
   `dotnet run --project src/Submission.GrpcClient --no-build`

## Cau hoi thiet ke

1. Ranh gioi: REST API ben ngoai xu ly HTTP va chuyen JSON sang Proto. Grading.GrpcService ben trong cham bai va tra diem.
2. `GradeSubmission` la RPC unary vi Submission.GrpcApi phai doi diem truoc khi tra HTTP 200 cho sinh vien.
3. Message vao gom `submission_id`, `assignment_id`, `student_id`, `answer_text`; message ra gom `submission_id`, `score`, `feedback`, `grader`.
4. Deadline la 3 giay. Neu dich vu cham tat hoac qua han, `RpcException` duoc doi thanh HTTP 503 thay vi 500.
5. Hai ben client va server dung chung `grading.proto`, Protobuf sinh ra lop stub va lop contract.

`Grading.GrpcService` dung `GrpcServices="Server"` de sinh lop `GradingServiceBase`; hai project `Submission.GrpcApi` va `Submission.GrpcClient` dung `GrpcServices="Client"` de sinh `GradingServiceClient`. API la Web project nhung van la gRPC client noi bo.

## Do REST va gRPC 100 lan

Khoi dong ca hai dich vu, sau do chay:

`dotnet run --project src/Submission.GrpcClient -- --benchmark`

Benchmark dung cung payload, warm-up 5 lan roi do 100 lan. `BENCH` khong duoc ghi vao lich su va khong tao log tung request. So lieu tren may chay bai:

| Do luong | REST/JSON | gRPC/Protobuf |
|---|---:|---:|
| Request payload | 134 B | 79 B (gom khung gRPC) |
| Response payload | 131 B | 84 B (gom khung gRPC) |
| 100 lan: client gui | 27,200 B | 32,300 B |
| 100 lan: client nhan | 29,000 B | 11,600 B |
| Tong byte tren socket | 56,200 B | 43,900 B (78%) |
| Thoi gian trong mot lan do | 36.6 ms | 51.7 ms |

Byte tren socket duoc dem bang `SocketsHttpHandler.ConnectCallback` va stream boc `NetworkStream`; no bao gom HTTP/1.1 hoac HTTP/2 framing, header va trao doi dieu khien, khong chi payload. So do thay gRPC giam tong byte trong lan nay nhung khong nhanh hon tren may cuc bo. Thoi gian thay doi theo tai may va khong phai cam ket hieu nang.

## API ngoai / RPC ben trong

- API ben ngoai: REST JSON tren cong 5000.
- RPC ben trong: HTTP/2 + Protobuf tren cong 5101.
- BT1 lich su: `GET /api/submissions/history/{studentId}` goi RPC `GetSubmissionHistory`.

## BT2-BT4

- BT2: `WatchSubmissions(WatchRequest)` la server streaming va loc theo `student_id`. Chay demo bang `dotnet run --project src/Submission.GrpcClient -- --watch-demo`. Khac unary, loi/ huy co the xay ra sau khi stream da mo; khi debug can theo doi ca server stream va reader o client.
- BT3: `POST /api/grading` cung logic cham diem bang REST de so sanh voi gRPC.
- BT4: `notification.proto` dinh nghia unary `SendNotification` va server streaming `WatchNotifications`. Unary phu hop gui mot thong bao va can xac nhan da nhan (notification id); streaming mo mot ket noi de nhan nhieu thong bao lien tiep, tranh polling.

## Bang thu pha loi

| Thao tac | Du doan | Ket qua da kiem tra | Giai thich |
|---|---|---|---|
| Tat `Grading.GrpcService`, POST `/api/submissions` | API tra 503, khong tra 500 | HTTP 503; chi tiet gRPC `DeadlineExceeded` | Deadline 3 giay het han khi server khong phan hoi; API map `RpcException` thanh 503 |
| POST thieu `answerText` | HTTP 400 | HTTP 400 | API kiem tra truong bat buoc truoc khi tao request Proto |
| Gui JSON hong | HTTP 400 | HTTP 400 (kiem tra qua `requests.http`) | JSON khong the binding vao request DTO |
| Goi cong 5101 bang HTTP/1.1 (`Invoke-WebRequest`) | Bi tu choi voi thong bao `An HTTP/1.x request was sent to an HTTP/2 only endpoint` | Da xac nhan thong bao tu Kestrel | Endpoint gRPC chi bat HTTP/2, khong phuc vu request HTTP/1.1 thong thuong |
| Goi `Divide` voi b = 0 trong CalcGrpc | `InvalidArgument` | Client nhan `InvalidArgument` | Server tu choi mau so bang 0 theo contract gRPC |
