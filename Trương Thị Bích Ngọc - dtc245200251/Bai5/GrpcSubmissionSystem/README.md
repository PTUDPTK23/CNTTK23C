# GrpcSubmissionSystem - Bai 5: Giao tiep giua cac dich vu voi gRPC (EduSubmit)

## 1. Cach chay he thong (3 cua so)

- **Cua so 1 (Dich vu cham noi bo - gRPC HTTP/2, cong 5101):**
  ```powershell
  dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
  ```
- **Cua so 2 (API cong ngoai - REST JSON, cong 5000):**
  ```powershell
  dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
  ```
- **Cua so 3 (Gui bai bang PowerShell / REST Client hoac chay client gRPC truc tiep):**
  ```powershell
  Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
  dotnet run --project src/Submission.GrpcClient -- http://localhost:5101
  ```

---

## 2. Giai thich thiet ke (5 cau hoi thiet ke gRPC)

1. **Ranh gioi:** `Submission.GrpcApi` dong vai tro API cong (gateway) nhan JSON/REST tu may khach ben ngoai o cong `5000`, sau do goi noi bo sang `Grading.GrpcService` qua gRPC o cong `5101`. Vi sinh vien can nhan diem ngay sau khi nop bai nen loi goi noi bo la RPC dong bo (`await`).
2. **Thu tuc:** `rpc GradeSubmission` kieu unary (1 yeu cau -> 1 phan hoi). Ngoai ra co `GetSubmissionHistory` (unary, BT1) va `WatchSubmissions` (server streaming, BT2).
3. **Thong diep:**
   - Dau vao `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - Dau ra `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
4. **Loi va thoi gian:** Dat `deadline` 3 giay va truyen `httpContext.RequestAborted` cho moi loi goi noi bo. Khi `Grading.GrpcService` tat hoac qua han, `Submission.GrpcApi` bat `RpcException` va tra HTTP `503 Service Unavailable` thay vi de lo `500`.
5. **Ket noi:** `Submission.GrpcApi` doc `"GradingUrl"` tu `appsettings.json` (`http://localhost:5101`), dang ky `GrpcChannel` va `GradingServiceClient` dang `Singleton` trong DI. Tep `grading.proto` dat tai `Grading.GrpcService/Protos/grading.proto` va duoc `Submission.GrpcApi` cung `Submission.GrpcClient` tham chieu chung.

---

## 3. Vi sao dung `GrpcServices="Server"` va `GrpcServices="Client"`, API ngoai vs noi bo

- **`GrpcServices="Server"` (`Grading.GrpcService`):** `Grpc.Tools` sinh lop message va lop co so `GradingService.GradingServiceBase` de dich vu ke thua va `override` cac thu tuc.
- **`GrpcServices="Client"` (`Submission.GrpcApi`, `Submission.GrpcClient`):** `Grpc.Tools` sinh lop message va `GradingService.GradingServiceClient` (client stub) de goi thu tuc tu xa ma khong sinh `GradingServiceBase`. Nho dung chung mot tep `.proto`, lech ten ham hay kieu du lieu se bi phat hien ngay luc bien dich.
- **API huong may khach (REST/JSON o cong 5000) vs API noi bo (gRPC/Protobuf o cong 5101):**
  - **Ben ngoai (REST):** Trinh duyet, dien thoai, REST Client goi duoc ngay bang HTTP/1.1 + JSON van ban, de go loi va tuong thich nguoc.
  - **Ben trong (gRPC):** Dich vu goi dich vu qua HTTP/2 + Protobuf nhi phan, kiem tra kieu luc bien dich, kich thuoc nho gon, ho tro streaming va deadline.

---

## 4. So do JSON vs Protobuf va giai thich

Ket qua do truc tiep tu `Submission.GrpcClient` voi cung mot bai nop (`submissionId=1001`, `assignmentId=1`, `studentId="SV001"`, `answerText` 60 ky tu):

| Loai goi tin | REST / JSON | gRPC / Protobuf (payload + 5B khung) | Ty le Protobuf / JSON | Ghi chu |
| ------------ | ----------- | ------------------------------------ | --------------------- | ------- |
| Yeu cau      | 134 B       | 79 B (74 B + 5 B khung)              | ~59%                  | Protobuf khong gui ten truong (`submissionId`, `answerText`...), chi gui so thu tu truong + gia tri |
| Phan hoi     | 127 B       | 84 B (79 B + 5 B khung)              | ~66%                  | Giam duoc phan ten truong JSON |
| Tong 1 luot  | 261 B       | 163 B                                | ~62%                  | Tiet kiem ~38% kich thuoc noi dung |

- **Giai thich:** Protobuf ma hoa nhi phan va chi truyen so thu tu truong (`1`, `2`, `3`, `4`) thay vi lap lai chuoi ten truong nhu JSON. Khi tinh ca header HTTP/2 va khung gRPC tren 100 lan goi (BT3), khoang cach thu hep lai con khoang ~81%, va o goi nho tren cung may, gRPC khong tu dong nhanh hon REST; loi the toc do cua gRPC the hien ro khi qua mang that, goi song song (multiplexing), thong diep lon hoac streaming.

---

## 5. Sua loi giao trinh (`thieu answerText`) va Bang pha thu

### Sua loi `thieu answerText`
Trong code goc giao trinh, neu JSON gui len thieu `answerText`, `request.AnswerText` bi `null` va khi gan vao `GradeSubmissionRequest.AnswerText` (chuoi Protobuf khong nhan `null`) se nem `ArgumentNullException` gay loi HTTP `500`.
- **Cach sua:** Trong `Submission.GrpcApi/Program.cs`, doi `SubmitAssignmentRequest.AnswerText` thanh `string?` va gan `var answerText = request.AnswerText ?? "";` (dong thoi trong `GradingService` cung dung `(request.AnswerText ?? "").Trim()`). Nho do ca thieu `answerText` khong con bi crash 500.

### Bang pha thu EduSubmit gRPC

| Thao tac | Du doan | Ket qua that | Giai thich |
| -------- | ------- | ------------ | ---------- |
| Tat `Grading.GrpcService` (cong 5101) roi gui `POST /api/submissions` | API bien bat `RpcException` va tra `503` | `HTTP 503 ServiceUnavailable` - `"Dich vu cham bai khong phan hoi"` (`DeadlineExceeded`) | Dich vu noi bo tat, API bien bat `RpcException` va chuyen thanh `503` ro rang |
| Doi `GradingUrl` trong `appsettings.json` thanh `http://localhost:5999` | Khong ket noi duoc, tra `503` | `HTTP 503 ServiceUnavailable` | Sai dia chi dich vu noi bo |
| Gui JSON thieu `answerText` (truoc khi sua) | Nem `ArgumentNullException` -> `500` | (Truoc khi sua) `500`; (Sau khi sua `?? ""`) `200`, `score = 3` | Chuoi Protobuf khong nhan `null`; da xu ly mac dinh chuoi rong |
| Mo `http://localhost:5101` bang trinh duyet (HTTP/1.1) | Trinh duyet bi tu choi do server chi noi HTTP/2 | `400 Bad Request` (`HTTP/1.x request ... HTTP/2 only endpoint`) | Dich vu gRPC noi bo chi dung HTTP/2, khong phuc vu trinh duyet |
| Xoa khoi `"Kestrel"` (`Protocols: Http2`) o `Grading.GrpcService` | Loi giao thuc HTTP/2 khi khong TLS -> API tra `503` | `503` (`gRPC Internal: HTTP_1_1_REQUIRED`) | Chay `http://` khong TLS bat buoc ep `Http2` cho Kestrel |

---

## 6. Bai tap cuoi chuong (BT1 - BT4)

- **BT1 (`GetSubmissionHistory`):** Da them `rpc GetSubmissionHistory (HistoryRequest) returns (HistoryReply)` dung ten va so thu tu truong trong `grading.proto`, luu lich su trong `SubmissionStore`, tra `InvalidArgument` neu `student_id` rong.
- **BT2 (`WatchSubmissions` - server streaming):** Da them `rpc WatchSubmissions (WatchRequest) returns (stream GradeRecord)` doc tu `Channel<GradeRecord>` trong `SubmissionStore` va dung khi `context.CancellationToken` huy.
  - *Khac biet khi go loi so voi unary:* Loi co the xay ra giua luong chu khong chi luc bat dau goi; can dat breakpoint trong vong `await foreach` va theo doi log ca hai phia (client + server) cung trang thai `CancellationToken`.
- **BT3 (`POST /api/grading`):** Da them endpoint REST `POST /api/grading` trong `Grading.GrpcService` dung chung `GradingRules.Evaluate` de so sanh cong bang voi gRPC.
- **BT4 (`notification.proto`):** Da thiet ke `src/Grading.GrpcService/Protos/notification.proto` voi:
  - `SendNotification` (unary): ben gui can biet chac thong bao da duoc tiep nhan (`notification_id`, `accepted`).
  - `WatchNotifications` (server streaming): may khach dang ky mot lan va nhan nhieu thong bao theo thoi gian thuc.
  - `enum NotificationKind` co gia tri `0` la `NOTIFICATION_KIND_UNSPECIFIED` theo chuan proto3.
