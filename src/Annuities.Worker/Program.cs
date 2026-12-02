using Annuities.Worker;

var builder = Host.CreateApplicationBuilder(args);

await builder.Services.AddWorkerAsync(builder.Configuration);

var host = builder.Build();

await host.RunAsync();
