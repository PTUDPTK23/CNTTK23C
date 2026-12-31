# GrpcSubmissionSystem

## Ghi chu xu ly loi (Buoc 8)
- **Nguyen nhan loi:** Khi client gui JSON thieu truong `answerText` (hoac `studentId`), gia tri trong C# la `null`. Trong khi do, kieu `string` cua Protocol Buffers khong chap nhan gia tri `null` va se nem ra `ArgumentNullException` (HTTP 500).
- **Cach khac phuc:** Su dung toan tu null-coalescing (`request.AnswerText ?? ""` va `request.StudentId ?? ""`) tai `Submission.GrpcApi` truoc khi dong goi vao `GradeSubmissionRequest` cua Protobuf.
