# EduSubmit

## Muc tieu
Nop bai qua API va cham bai bat dong bo bang RabbitMQ, Worker Service va queue `edusubmit.grading.jobs`.

## Cau truc
- `src/EduSubmit.Contracts`: contract va ten queue.
- `src/Submission.Api`: Minimal API, `SubmissionStore`, `RabbitMqPublisher`.
- `src/Grading.Worker`: Worker cham bai.
- `src/Notification.Worker`: worker minh hoa chia viec tren cung queue.
- `requests.http`: cac request REST Client.

## Kien truc
Client -> POST `/api/submissions` -> SubmissionStore (Processing) -> RabbitMqPublisher -> queue -> Grading.Worker.

API tra HTTP 202 ngay sau khi da queue message, khong cho worker cham xong. Worker khong can mo HTTP port vi chi doc RabbitMQ. SubmissionStore trong RAM chi dung hoc tap; he thong that can dung database.

## Chay
```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
dotnet build .\AsyncQueueSubmissionSystem.slnx

dotnet run --project .\src\Submission.Api
dotnet run --project .\src\Grading.Worker
```

Chay API dung launch profile HTTP tai URL `http://localhost:5096`; `requests.http` da dat baseURL dung port nay.

Worker khac co the chay:
```powershell
$env:WORKER_NAME="W1"; $env:GRADING_DELAY_SECONDS="2"; dotnet run --project .\src\Grading.Worker
$env:WORKER_NAME="W2"; $env:GRADING_DELAY_SECONDS="2"; dotnet run --project .\src\Grading.Worker
$env:WORKER_NAME="W3"; $env:GRADING_DELAY_SECONDS="2"; dotnet run --project .\src\Grading.Worker
```

Moi terminal phai mo bang mot PowerShell rieng de moi bien moi truong phu hop.

## Cham diem
- AnswerText >=80 ky tu: 10
- >=40: 8
- >=12: 6
- con lai: 3

## BT1 - Priority
`Priority` o request va job mac dinh bang 1; hop le 1-3, 9 tra 400. Day khong phai RabbitMQ message priority vi khong khai bao `x-max-priority`.

## BT2 - Ba Worker, muoi submission
Competing Consumers la nhieu consumer cung dang ky tren mot queue. RabbitMQ giao moi delivery cho mot consumer, khong tao queue rieng cho tung worker; so luong moi worker nhan co the lech do thoi diem ket noi, prefetch va toc do xu ly.

Da chay 3 process Grading.Worker (W1, W2, W3), moi worker dat `GRADING_DELAY_SECONDS=2`. Script `.\scripts\Submit-Batch.ps1 -Count 10` gui qua API that va kiem tra tung response HTTP 202.

| Worker | SubmissionId da xu ly | So luong |
|---|---|---:|
| W1 | 2, 6, 9 | 3 |
| W2 | 3, 5, 8 | 3 |
| W3 | 1, 4, 7, 10 | 4 |
| Tong | 1-10 | 10 |

Ket qua thuc te: da gui 10, da xu ly va ACK 10; sau khi xu ly Ready=0, Unacked=0. Khong gia dinh phan phoi can bang.

Chay trong ba PowerShell rieng:
```powershell
$env:WORKER_NAME="W1"; $env:GRADING_DELAY_SECONDS="2"; dotnet run --project .\src\Grading.Worker
$env:WORKER_NAME="W2"; $env:GRADING_DELAY_SECONDS="2"; dotnet run --project .\src\Grading.Worker
$env:WORKER_NAME="W3"; $env:GRADING_DELAY_SECONDS="2"; dotnet run --project .\src\Grading.Worker
```

## BT3 - Worker dung truoc ACK
Da chay thuc te voi `GRADING_DELAY_SECONDS=60` de co thoi gian quan sat:

1. W1 log bat dau cham `SubmissionId=12`, chua co log hoan tat/ACK.
2. RabbitMQ Management cho thay Ready=0, Unacked=1.
3. Dung cuong buc process W1 truoc khi het 60 giay. Sau khi connection dong: Ready=1, Unacked=0, Consumers=0.
4. Khoi dong W2. Log W2 nhan lai `SubmissionId=12`, cham Score=8 va ACK.
5. RabbitMQ sau do: Ready=0, Unacked=0, `redeliver=1`. Ack counter tang tu 11 len 12.

Message khong mat vi queue durable, message persistent va chua duoc ACK; RabbitMQ dua delivery chua ACK tro lai queue khi connection consumer dong. `autoAck=false` bat buoc consumer phai ACK sau xu ly thanh cong. Day la at-least-once: message se duoc giao lai neu chua co ACK, nhung co the xu ly trung neu worker da tao side effect roi chet truoc ACK. Idempotency giup lap lai cung submission khong lap side effect (vi du luu SubmissionId duy nhat va bo qua ket qua da ap dung).

## BT4 - Notification.Worker canh tranh message
Grading.Worker va Notification.Worker cung nghe queue `edusubmit.grading.jobs`, cung `autoAck=false` va prefetch=1. Notification.Worker co the dat `NOTIFICATION_DELAY_SECONDS` (mac dinh 1) de mo phong xu ly; no log ten worker, SubmissionId nhan va ACK sau xu ly.

Da chay hai worker dong thoi, moi worker delay 1 giay, gui 10 submission qua API (SubmissionId 43-52):

| Worker | SubmissionId da nhan | So luong |
|---|---|---:|
| Grading.Worker | 43, 45, 47, 49, 51 | 5 |
| Notification.Worker | 44, 46, 48, 50, 52 | 5 |
| Tong | 43-52 | 10 |

Ket qua sau khi hoan tat: 10 message da ACK, Ready=0, Unacked=0, consumers=2. Moi submission chi duoc giao cho mot trong hai worker, khong phai ca hai. Phan chia co the khong deu; worker nhanh hon co the nhan nhieu delivery hon.

## Competing Consumers va Fanout Exchange

| Competing Consumers (demo hien tai) | Fanout (broadcast) |
|---|---|
| Mot queue dung chung; cac consumer chia nhau delivery. | Moi subscriber co queue rieng; moi queue nhan mot ban sao. |
| Mot message chi toi mot consumer trong mot lan giao. | Mot message duoc exchange route toi tat ca queue da bind. |
| Phu hop chia tai cong viec grading. | Phu hop khi ca grading va notification deu phai nhan moi su kien. |

Fanout la de xuat, khong thay doi kien truc chinh cua bai:

```mermaid
flowchart LR
    P[Submission API publisher] --> X((Fanout Exchange))
    X --> QG[grading.jobs queue]
    X --> QN[notification.jobs queue]
    QG --> G[Grading.Worker]
    QN --> N[Notification.Worker]
```

Tao Fanout Exchange; tao queue rieng cho grading va notification; bind ca hai queue vao exchange; publisher publish mot lan vao exchange. Exchange tao ban sao vao tung queue de moi subscriber xu ly doc lap.

## Pha thu
| Thao tac | Du doan | Ket qua thuc te | Giai thich |
|---|---|---|---|
| POST thieu AnswerText | 400 | 400 (da kiem thu) | Validation tra loi truoc khi publish |
| POST JSON sai cu phap | 400 | Chua kiem thu bang REST test; code da co model binding JSON | Model binding/MIME binding tu choi JSON loi |
| Tắt RabbitMQ roi POST | 503 | Chua kiem thu | API khong bi chet khoi dong; publisher bao RabbitMQ unavailable |
| Priority=9 | 400 | 400 (da kiem thu) | Priority phai nam trong 1-3 |
| Doi ten queue Worker | Worker khong nhan | Chua kiem thu | Queue name phai giong API |
| Notification Worker cung queue | Chia hoac khong nhan moi message | Chua kiem thu | Competing Consumers, khong broadcast |

## Ket qua smoke test da chay
- RabbitMQ container khoi dong thanh cong va queue `edusubmit.grading.jobs` duoc tao.
- GET `/` tra 200.
- POST hop le tra `submissionId=1`, `status=Processing`, `statusUrl=/api/submissions/1`.
- Worker `W1` nhan `SubmissionId=1`, `StudentId=SV001`, `Priority=3`, tinh diem `10`, roi ACK.
- Queue sau ACK: Ready=0, Unacked=0, tong ack=1.
- GET `/api/submissions/1` van tra `Processing` vi Worker khong goi nguoc API trong phan co ban.

## Script gui batch
`.\scripts\Submit-Batch.ps1 -Count 10` gui request that toi API, kiem tra moi status code la 202, va in SubmissionId nhan duoc. Co the doi URL:

```powershell
.\scripts\Submit-Batch.ps1 -BaseUrl "http://localhost:5096" -Count 10
```

## Anh minh chung can chup
Anh chua duoc tao tu dong. Khi nop bai, chup anh that tu:
- RabbitMQ Management > Queues > `edusubmit.grading.jobs`: BT2 va BT4 sau hoan tat co Ready=0, Unacked=0.
- BT3 khi W1 dang xu ly: Ready=0, Unacked=1; sau khi W1 dung: Ready=1, Unacked=0; sau W2 ACK: Ready=0, Unacked=0.
- Ba terminal BT2 hien ten W1/W2/W3 va log SubmissionId.
- Hai terminal BT4 hien SubmissionId khac nhau cua Grading.Worker va Notification.Worker.
- Terminal API/script hien 10 phan hoi HTTP 202.
