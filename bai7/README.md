# Bai 7 - PubSubDemo (RabbitMQ Topic Exchange)

- MSSV: dtc245140150
- Broker: Docker container rmq-dtc245140150 (rabbitmq:3.13-management, cong 5672 / 15672)
- Exchange: demo.events (topic, durable: true)

## Cach chay
1. Khoi dong RabbitMQ: docker run -d --name rmq-dtc245140150 --hostname rmq-dtc245140150 -p 5672:5672 -p 15672:15672 rabbitmq:3.13-management
2. Tai thu muc PubSubDemo, chay 3 Subscriber:
   - dotnet run --project src/EventSubscriber -- "order.*"
   - dotnet run --project src/EventSubscriber -- "user.*"
   - dotnet run --project src/EventSubscriber -- "#"
3. Tai thu muc PubSubDemo, chay Publisher:
   - dotnet run --project src/EventPublisher

## Ket qua ky vong
- order.* nhan 3 su kien (order.created, order.paid, order.shipped)
- user.* nhan 2 su kien (user.registered, user.updated)
- # nhan du 5 su kien va BasicAckAsync

## Anh minh chung trong anh/
- B2.png: Log 4 terminal (3 subscriber + 1 publisher)
- B3.png: Trang demo.events -> Bindings tren RabbitMQ Management UI
