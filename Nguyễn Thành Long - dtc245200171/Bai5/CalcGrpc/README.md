# CalcGrpc

## Chay thu

Mo hai terminal tai thu muc `Bai5`:

1. `dotnet run --project CalcGrpc/src/CalcGrpcService --urls http://localhost:5200`
2. `dotnet run --project CalcGrpc/src/CalcGrpcClient`

Client in ket qua Add, Subtract, Multiply, loi `InvalidArgument` khi chia 0 va 10 dong bang cuu chuong streaming.

## Thiet ke

- `calculator.proto` la hop dong chung; so thu tu cac field la wire identifier va khong duoc doi tuy tien.
- Server khai bao `<Protobuf ... GrpcServices="Server" />` de sinh `CalculatorBase`, ke thua lop nay de xu ly RPC.
- Client khai bao `GrpcServices="Client"` de sinh `CalculatorClient`, tao `GrpcChannel` va goi phuong thuc qua HTTP/2.
- Bon phep tinh dung unary RPC vi moi request chi can mot ket qua; `MultiplicationTable` dung server streaming vi mot request tra ve nhieu dong theo thoi gian.
- Chia cho 0 tra `InvalidArgument`; client streaming doc response cho den khi server ket thuc.

## Kiem tra

`dotnet build CalcGrpc/CalcGrpc.slnx` phai thanh cong. Client mau cho ket qua Add(10,20)=30, Subtract(10,3)=7, Multiply(7,6)=42, 10 dong bang cuu chuong va loi chia 0 ro rang.
