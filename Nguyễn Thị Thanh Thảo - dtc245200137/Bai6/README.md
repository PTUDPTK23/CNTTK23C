# Bai 6: AsyncQueueSubmissionSystem
- Sinh vien: Nguyen Thi Thanh Thao (dtc245200137)
- Mon: PTUDPT-K23C (.NET 10, RabbitMQ, RabbitMQ.Client 7.2.2)

## 1. Cau truc
- src/EduSubmit.Contracts, src/Submission.Api, src/Grading.Worker"
  "
  
`powershell
docker start edusubmit-rabbitmq
dotnet build AsyncQueueSubmissionSystem.slnx
dotnet run --project src/Submission.Api --urls http://localhost:5000
$env:GRADING_DELAY_SECONDS="2"; $env:WORKER_NAME="W1"; dotnet run --project src/Grading.Worker
`"
  "
  
![Minh chung 1](images/image1.png)

![Minh chung 2](images/image2.png)

![Minh chung 3](images/image3.png)

![Minh chung 4](images/image4.png)

![Minh chung 5](images/image5.png)

![Minh chung 6](images/image6.png)

![Minh chung 7](images/image7.png)

![Minh chung 8](images/image8.png)

![Minh chung 9](images/image9.png)

![Minh chung 10](images/image10.png)

![Minh chung 11](images/image11.png)

![Minh chung 12](images/image12.png)

![Minh chung 13](images/image13.png)

![Minh chung 14](images/image14.png)

![Minh chung 15](images/image15.png)

![Minh chung 16](images/image16.png)

![Minh chung 17](images/image17.png)

![Minh chung 18](images/image18.png)

![Minh chung 19](images/image19.png)

![Minh chung 20](images/image20.png)

## 4. Bang pha thu
| STT | Kich ban | Du lieu | Ky vong | Thuc te |
| --- | --- | --- | --- | --- |
| 1 | Hop le | priority: 3, du truong | 202 (Processing) | Dat (202) |
| 2 | Sai priority | priority: 9 | 400 Bad Request | Dat (400) |
| 3 | Thieu nswerText | Khong co nswerText | 400 Bad Request | Dat (400) |
| 4 | Broker dung | Gui bai khi RabbitMQ tat | Loi ket noi / 500 | Da ghi nhan |

## 5. Cau hoi on tap
- **Tach API va Worker qua Queue:** API tra 202 nhanh, chiu tai tot, scale worker doc lap.
- **Manual ACK & edelivered (GIAO LAI):** Chua ACK khi worker tat dot ngot thi RabbitMQ dua tin lai cho worker khac xu ly.
- **Nhieu worker:** RabbitMQ chia job cho cac worker ranh, tang toc do xu ly song song.
