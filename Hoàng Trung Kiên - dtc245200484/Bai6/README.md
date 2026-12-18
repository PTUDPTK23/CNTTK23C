# Bài 6 – RabbitMQ và Worker Service

## 1. Giới thiệu

Bài tập xây dựng ứng dụng xử lý công việc bất đồng bộ sử dụng RabbitMQ làm hệ thống hàng đợi thông điệp.

Hệ thống gồm ba project:

- **Messaging.Contracts:** Chứa cấu trúc thông điệp và tên hàng đợi dùng chung.
- **MessageSender:** Ứng dụng gửi công việc vào RabbitMQ.
- **TaskProcessor:** Worker Service nhận và xử lý công việc từ hàng đợi.

Công nghệ sử dụng:

- .NET 10
- C#
- RabbitMQ
- RabbitMQ.Client 7.2.2
- Docker

Ngoài ra, bài thực hành còn xây dựng hệ thống EduSubmit để áp dụng RabbitMQ vào quá trình xử lý bài nộp bất đồng bộ.

## 2. Cấu trúc project

```text
TaskQueueDemo/
├── TaskQueueDemo.slnx
├── README.md
└── src/
    ├── Messaging.Contracts/
    │   └── TaskMessage.cs
    ├── MessageSender/
    │   ├── Program.cs
    │   └── MessageSender.csproj
    └── TaskProcessor/
        ├── Program.cs
        ├── QueueWorker.cs
        ├── appsettings.json
        └── TaskProcessor.csproj
```

## 3. Khởi chạy RabbitMQ bằng Docker

Sử dụng Docker để chạy RabbitMQ Management:

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Thông tin truy cập RabbitMQ Management:

- Địa chỉ: http://localhost:15672
- Username: `guest`
- Password: `guest`
- AMQP Port: 5672
- Management Port: 15672

## 4. Tạo Solution và các project

Tạo Solution `TaskQueueDemo.slnx` và ba project:

- Messaging.Contracts: Class Library.
- MessageSender: Console Application.
- TaskProcessor: Worker Service.

Thêm các project vào Solution và thiết lập tham chiếu đến `Messaging.Contracts`.

Cài đặt thư viện RabbitMQ.Client phiên bản 7.2.2 cho hai project MessageSender và TaskProcessor.

## 5. Xây dựng Messaging.Contracts

Tạo file `TaskMessage.cs` để định nghĩa tên hàng đợi và cấu trúc thông điệp dùng chung.

```csharp
namespace Messaging.Contracts;

public static class QueueNames
{
    public const string TaskQueue = "demo.task.queue";
}

public sealed record TaskMessage(
    string TaskId,
    string TaskName,
    int Priority,
    DateTimeOffset CreatedAt);
```

Thông điệp gồm mã công việc, tên công việc, độ ưu tiên và thời gian tạo.

## 6. Xây dựng MessageSender

MessageSender thực hiện các nhiệm vụ:

- Kết nối đến RabbitMQ.
- Khai báo hàng đợi `demo.task.queue`.
- Tạo thông điệp công việc.
- Chuyển đổi thông điệp sang định dạng JSON.
- Gửi thông điệp vào hàng đợi thông qua Default Exchange.
- Đánh dấu thông điệp Persistent để hỗ trợ lưu trữ bền vững.

Chương trình hỗ trợ gửi nhiều công việc và gửi thông điệp phục vụ kiểm thử ACK/NACK.

Các lệnh chạy:

Gửi 5 công việc:

```powershell
dotnet run --project src/MessageSender -- 5
```

Gửi một công việc tạm thời để kiểm tra NACK và requeue:

```powershell
dotnet run --project src/MessageSender -- 1 tam-thoi
```

Gửi thông điệp JSON không hợp lệ:

```powershell
dotnet run --project src/MessageSender -- hong
```

## 7. Xây dựng TaskProcessor

TaskProcessor sử dụng Worker Service và BackgroundService để nhận thông điệp từ RabbitMQ.

Các nhiệm vụ chính:

- Kết nối đến RabbitMQ.
- Khai báo hàng đợi cần nhận thông điệp.
- Tạo AsyncEventingBasicConsumer.
- Nhận và giải mã thông điệp JSON thành TaskMessage.
- Xử lý công việc.
- Gửi ACK khi xử lý thành công.
- Gửi NACK khi thông điệp không hợp lệ hoặc cần thử lại.

Worker sử dụng `autoAck: false` để chủ động xác nhận thông điệp sau khi xử lý.

## 8. Xử lý ACK và NACK

Hệ thống sử dụng cơ chế xác nhận thông điệp:

- **ACK:** Xác nhận xử lý thành công, RabbitMQ loại bỏ thông điệp khỏi hàng đợi.
- **NACK với requeue = true:** Đưa thông điệp trở lại hàng đợi để thử xử lý lại.
- **NACK với requeue = false:** Không đưa thông điệp trở lại hàng đợi.

Các trường hợp đã thực hiện:

1. Gửi công việc bình thường và xác nhận Worker xử lý thành công.
2. Gửi công việc tạm thời, Worker thực hiện NACK và đưa thông điệp trở lại hàng đợi.
3. Gửi thông điệp JSON không hợp lệ, Worker thực hiện NACK với `requeue = false`.

## 9. Cấu hình Worker và vòng đời kết nối

Cấu hình được đặt trong file `src/TaskProcessor/appsettings.json`:

```json
{
  "RabbitMQ": {
    "HostName": "localhost"
  },
  "Worker": {
    "Name": "W1",
    "DelaySeconds": 2,
    "PrefetchCount": 1
  }
}
```

Các thông số:

- `RabbitMQ:HostName`: Địa chỉ RabbitMQ.
- `Worker:Name`: Tên Worker.
- `Worker:DelaySeconds`: Thời gian xử lý mỗi công việc.
- `Worker:PrefetchCount`: Số lượng thông điệp Worker nhận trước khi xác nhận.

Có thể ghi đè cấu hình bằng biến môi trường:

```powershell
$env:RabbitMQ__HostName="10.0.0.5"
```

Có thể thay đổi tên Worker khi chạy:

```powershell
dotnet run --project src/TaskProcessor -- --Worker:Name=W2
```

Connection được đăng ký Singleton để sử dụng trong vòng đời ứng dụng. Worker sử dụng cấu hình được cung cấp và đóng tài nguyên khi ứng dụng dừng.

## 10. Kiểm thử nhiều Worker và Prefetch

Chạy Worker thứ nhất:

```powershell
dotnet run --project src/TaskProcessor
```

Chạy Worker thứ hai ở một cửa sổ PowerShell khác:

```powershell
dotnet run --project src/TaskProcessor -- --Worker:Name=W2
```

Gửi 5 công việc:

```powershell
dotnet run --project src/MessageSender -- 5
```

Kết quả kiểm thử:

- Hai Worker cùng nhận công việc từ hàng đợi.
- Các công việc được phân phối cho cả W1 và W2.
- PrefetchCount được đặt bằng 1.
- Các công việc được xử lý và xác nhận bằng ACK.
- Sau khi xử lý xong, số lượng Ready và Unacked trong RabbitMQ đều bằng 0.

### 10.1. Ý nghĩa của Ready và Unacked

Trong RabbitMQ Management:

- **Ready:** Số thông điệp đang nằm trong hàng đợi và chưa được giao cho Consumer.
- **Unacked:** Số thông điệp đã được giao cho Consumer nhưng chưa được xác nhận bằng ACK.

Khi Worker xử lý xong và gửi ACK, thông điệp được loại bỏ khỏi hàng đợi và số lượng Unacked giảm xuống.

Nếu Worker nhận thông điệp nhưng chưa ACK rồi bị dừng, RabbitMQ có thể đưa thông điệp trở lại trạng thái Ready để Consumer khác tiếp tục xử lý.

### 10.2. Luồng xử lý công việc

Quá trình xử lý công việc bất đồng bộ gồm 5 bước:

1. MessageSender tạo thông điệp công việc.
2. MessageSender chuyển thông điệp thành JSON và gửi đến RabbitMQ.
3. RabbitMQ nhận thông điệp và đưa vào hàng đợi.
4. TaskProcessor nhận thông điệp, giải mã và thực hiện xử lý.
5. Worker gửi ACK nếu xử lý thành công hoặc NACK nếu xử lý thất bại.

## 11. Phá thử TaskQueueDemo

Mục đích: kiểm tra hành vi của RabbitMQ và Worker khi cấu hình sai hoặc xảy ra sự cố.

| Thao tác kiểm thử | Dự đoán | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|
| Đặt `autoAck: true`, dừng Worker khi đang xử lý | Thông điệp có thể bị mất. | Thông điệp bị mất sau khi Worker dừng, số lượng Ready giảm. | RabbitMQ xóa thông điệp ngay khi giao cho Consumer. | |
| Quên gọi `BasicAckAsync` | Unacked tăng và thông điệp chưa được xác nhận. | Unacked tăng lên 1. Khi dừng Worker, thông điệp được đưa lại hàng đợi Ready. | RabbitMQ chờ Consumer xác nhận xử lý. | |
| Receiver khai báo sai tên hàng đợi | Worker không nhận được thông điệp từ hàng đợi chính. | Worker chờ nhận thông điệp ở hàng đợi mới, trong khi hàng đợi chính vẫn còn thông điệp. | Khai báo tên khác có thể tạo ra một hàng đợi mới. | |
| Khai báo lại hàng đợi với `durable: false` | RabbitMQ phát sinh lỗi 406. | Xuất hiện lỗi `PRECONDITION_FAILED`, Worker không thể khai báo lại hàng đợi với cấu hình khác. | Các tham số khai báo hàng đợi phải tương thích với hàng đợi đã tồn tại. | |

### 11.1. Kiểm thử phá hoại EduSubmit

| Thao tác kiểm thử | Dự đoán | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|
| PT1: Gửi yêu cầu thiếu `answerText` | API từ chối dữ liệu không hợp lệ. | API trả về `400 Bad Request`. | API kiểm tra dữ liệu đầu vào trước khi gửi thông điệp vào RabbitMQ. | ![PT1](anh/PT1.png) |
| PT2: Gửi JSON không hợp lệ | API không thể đọc nội dung JSON. | API trả về `400 Bad Request`. | Dữ liệu JSON sai định dạng không được đưa vào hàng đợi. | ![PT2](anh/PT2.png) |
| PT3: Dừng RabbitMQ rồi gửi bài | API không thể gửi thông điệp đến RabbitMQ. | API trả về `500 Internal Server Error`. | Submission API không thể kết nối đến RabbitMQ để publish thông điệp. | ![PT3](anh/PT3.png) |
| PT4: Tạm dừng RabbitMQ rồi gửi bài | Yêu cầu gửi bài bị chờ do RabbitMQ không phản hồi. | Yêu cầu bị chờ hoặc hết thời gian chờ khi RabbitMQ đang pause. | Khi RabbitMQ bị tạm dừng, API không thể hoàn tất thao tác gửi thông điệp. | ![PT4](anh/PT4.png) |

## 12. Kiểm thử API bằng requests.http

File `requests.http` được sử dụng để kiểm tra các chức năng của Submission API.

Các trường hợp kiểm thử chính:

| Mã | Nội dung kiểm thử | Kết quả mong đợi |
|---|---|---|
| KT1 | Kiểm tra API bằng GET `/` | 200 OK |
| KT2 | Gửi bài hợp lệ | 202 Accepted |
| KT3 | Kiểm tra trạng thái bài nộp | 200 OK |
| KT4 | Tìm bài nộp không tồn tại | 404 Not Found |
| KT5 | Gửi bài thiếu AnswerText | 400 Bad Request |
| KT6 | Gửi JSON không hợp lệ | 400 Bad Request |
| KT7 | Gửi bài khi RabbitMQ không hoạt động | 500 Internal Server Error |

Các trường hợp kiểm thử bổ sung:

- TC1: Gửi bài với Priority 1.
- TC2: Gửi bài với Priority 2.
- TC3: Gửi bài với Priority 3.
- TC4: Gửi bài với Priority không hợp lệ.
- TC5: StudentId bị bỏ trống.
- TC6: AnswerText bị bỏ trống.

Các kết quả mong đợi được ghi chú trực tiếp trong file `requests.http`.

## 13. Minh chứng chạy hệ thống

### 13.1. CD1 – Submission API và Grading Worker

Minh chứng hai tiến trình Submission API và Grading Worker đang chạy.

![CD1](anh/CD1.png)

### 13.2. CD2 – RabbitMQ Management

Minh chứng trang RabbitMQ Management, hiển thị hàng đợi `edusubmit.grading.jobs` và các thông số Ready, Unacked.

![CD2](anh/CD2.png)

## 14. Giải thích cơ chế xử lý bất đồng bộ trong EduSubmit

### 14.1. Vì sao API trả về 202 Accepted thay vì 200 OK?

Khi người dùng gửi bài, Submission API tiếp nhận yêu cầu, kiểm tra dữ liệu và đưa thông điệp vào hàng đợi RabbitMQ để Worker xử lý.

API trả về `202 Accepted` vì yêu cầu đã được chấp nhận nhưng quá trình chấm bài chưa hoàn thành. Worker sẽ nhận thông điệp từ RabbitMQ và thực hiện xử lý sau đó.

Không sử dụng `200 OK` trong trường hợp này vì API chưa có kết quả xử lý cuối cùng để trả về cho người dùng. Người dùng có thể sử dụng `submissionId` để kiểm tra trạng thái bài nộp.

### 14.2. Cơ chế nhiều Worker cùng đọc một hàng đợi

Khi có nhiều Worker cùng đăng ký nhận thông điệp từ một hàng đợi RabbitMQ, RabbitMQ sử dụng cơ chế phân phối công việc giữa các Consumer.

Ví dụ: Grading.Worker W1 và W2 cùng đọc hàng đợi `edusubmit.grading.jobs`.

- W1 và W2 cùng nhận công việc từ một hàng đợi.
- Mỗi thông điệp được RabbitMQ phân phối cho một Consumer, không phải gửi đồng thời cho tất cả Worker.
- Worker xử lý thành công sẽ gửi ACK để xác nhận thông điệp.
- Nếu Worker chưa ACK mà bị dừng, RabbitMQ có thể đưa thông điệp trở lại hàng đợi để Consumer khác xử lý.

**Đối với Notification.Worker:**

Nếu Notification.Worker cùng đọc trực tiếp hàng đợi `edusubmit.grading.jobs` với Grading.Worker thì hai loại Worker sẽ cạnh tranh nhận thông điệp. Một thông điệp chỉ được giao cho một Consumer, vì vậy không đảm bảo cả hai Worker đều nhận được cùng một thông điệp.

Nếu muốn Grading.Worker và Notification.Worker đều nhận được bản sao của mỗi thông điệp, cần sử dụng mô hình Publish/Subscribe. Có thể khai báo một Fanout Exchange và tạo hai hàng đợi riêng, mỗi hàng đợi được bind vào Exchange đó:

- `edusubmit.grading.jobs`: dành cho Grading.Worker.
- `edusubmit.notification.jobs`: dành cho Notification.Worker.

Khi Publisher gửi một thông điệp vào Fanout Exchange, RabbitMQ sẽ định tuyến một bản sao đến từng hàng đợi đã bind. Nhờ vậy, hai loại Worker có thể xử lý độc lập mà không cạnh tranh thông điệp với nhau.

## 15. Kết luận

Qua bài thực hành, em hiểu được cách sử dụng RabbitMQ để xây dựng hệ thống xử lý công việc bất đồng bộ, cách Worker nhận và xử lý thông điệp, cơ chế ACK/NACK và cách phân phối công việc khi có nhiều Worker cùng hoạt động.

Ngoài ra, em hiểu được sự khác nhau giữa mô hình Competing Consumers và Publish/Subscribe khi thiết kế hệ thống sử dụng nhiều Worker.