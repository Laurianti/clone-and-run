using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);
builder.ConfigureFunctionsWebApplication();
builder.Services.AddSingleton(new BlobServiceClient(
    new Uri(Environment.GetEnvironmentVariable("NotesStorageUrl")!), new DefaultAzureCredential()));
builder.Build().Run();
