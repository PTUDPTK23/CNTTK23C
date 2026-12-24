# Hướng dẫn chạy, lấy minh chứng và nộp (không commit tệp này)

Cần: .NET 10 SDK (kiểm tra `dotnet --version`), Docker Desktop đang chạy.
Nếu máy dùng .NET 8 hoặc 9: đổi `net10.0` trong các tệp .csproj (và phiên bản Microsoft.Extensions.Hosting) cho khớp; bản SDK cũ hơn 9.0.200 không đọc được .slnx.

Giải nén, chép thư mục Bai6 vào thư mục của bạn trong repo lớp. Mọi lệnh dưới đây đứng tại Bai6.

## 1. Build
    dotnet build TaskQueueDemo/TaskQueueDemo.slnx
    dotnet build AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx

## 2. RabbitMQ (cửa sổ 1)
    docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
Trang quản trị: http://localhost:15672 (guest/guest)

## 3. TaskQueueDemo
    dotnet run --project TaskQueueDemo/src/MessageSender -- 5          # chụp Ready = 5
    dotnet run --project TaskQueueDemo/src/TaskProcessor
    dotnet run --project TaskQueueDemo/src/MessageSender -- 3 gap 3    # mức 3, xong sau 1 giây
    dotnet run --project TaskQueueDemo/src/MessageSender -- 1 tam-thoi # GIAO LAI
    dotnet run --project TaskQueueDemo/src/MessageSender -- hong       # bị từ chối

## 4. EduSubmit
    dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api
Gửi các ca trong requests.http (tiện ích REST Client của VS Code). Sau đó bật worker:
    dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker

## 5. BT2 (3 worker, 10 bài)
Mở 3 cửa sổ, mỗi cửa sổ đặt một tên W1, W2, W3:
    $env:WORKER_NAME="W1"; dotnet run --no-build --project AsyncQueueSubmissionSystem/src/Grading.Worker
Gửi 10 bài:
    1..10 | % { Invoke-RestMethod -Method Post http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"bai lam thu nghiem"}' }
Ghi số bài của từng worker vào README.

## 6. BT3 (giao lại)
Tắt hết worker, rồi:
    $env:GRADING_DELAY_SECONDS="10"; dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
Nộp 1 bài, chụp Unacked = 1, Ctrl+C khi đang chấm, chụp Ready = 1, bật lại, thấy "GIAO LAI".

## 7. BT4
Chạy 1 Grading.Worker và:
    dotnet run --project AsyncQueueSubmissionSystem/src/Notification.Worker
Nộp 4 bài, ghi kết quả vào README.

## 8. Phá thử
Điền cột Dự đoán TRƯỚC, chạy, rồi điền Kết quả thật. Lưu ảnh vào Bai6/images và chèn vào README.

## 9. Git (ít nhất 8 commit; commit sau khi chạy thử từng phần)
    git checkout -b bai6
    git add .gitignore; git commit -m "Bai6 - B1: gitignore"
    git add TaskQueueDemo/*.slnx TaskQueueDemo/src/Messaging.Contracts; git commit -m "Bai6 - B3: hop dong TaskQueueDemo"
    git add TaskQueueDemo/src/MessageSender; git commit -m "Bai6 - B4: MessageSender gui viec"
    git add TaskQueueDemo/src/TaskProcessor; git commit -m "Bai6 - B7: worker ack nack"
    git add AsyncQueueSubmissionSystem/*.slnx AsyncQueueSubmissionSystem/src/EduSubmit.Contracts; git commit -m "Bai6 - E1: solution va contracts"
    git add AsyncQueueSubmissionSystem/src/Submission.Api; git commit -m "Bai6 - E3: API tra 202 va gui viec"
    git add AsyncQueueSubmissionSystem/src/Grading.Worker; git commit -m "Bai6 - E5: Grading.Worker cham bai"
    git add AsyncQueueSubmissionSystem/src/Notification.Worker; git commit -m "Bai6 - BT4: Notification.Worker"
    git add AsyncQueueSubmissionSystem/requests.http; git commit -m "Bai6 - requests.http"
    git add README.md images; git commit -m "Bai6 - README va minh chung"
    git push -u origin bai6
Tạo PR tên "Bai6 - MSSV - Họ tên". Kiểm tra PR không có bin/, obj/ và chỉ sửa thư mục của bạn.
