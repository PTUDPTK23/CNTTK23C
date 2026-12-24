$ErrorActionPreference = 'Stop'
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200225 --rm -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
