using Analytics.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<AnalyticsWorker>();
var host = builder.Build();
try
{
    await host.RunAsync();
}
catch (Exception exception)
{
    // BT3: thoat vi loi -> ma thoat 1 -> Docker "restart: on-failure" khoi dong lai worker
    Console.Error.WriteLine($"Analytics.Worker dung vi loi: {exception.Message}");
    Environment.ExitCode = 1;
}
return Environment.ExitCode;
