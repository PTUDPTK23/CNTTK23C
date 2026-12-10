using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");

var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var subReply = await client.SubtractAsync(new CalcRequest { A = 10, B = 3 });
Console.WriteLine($"Subtract(10, 3) = {subReply.Result}");

var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

var divReply = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divReply.Result}");
