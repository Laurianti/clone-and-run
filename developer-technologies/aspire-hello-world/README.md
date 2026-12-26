# Run two .NET services and a cache with Aspire

Starts an API, a Blazor site that calls it and a Redis cache in a container, all with one command. The Aspire dashboard shows their logs, traces and metrics. Everything runs on your computer.

- **Time:** 5 minutes, plus a download of 350 MB
- **Cost:** nothing
- **Guide:** [Hello world with Aspire: two .NET services and a cache, seen from the dashboard](https://www.extranetsrl.it/en/blog/aspire-hello-world-dotnet/)

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later and [Docker](https://docs.docker.com/get-started/get-docker/), running.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs aspire-hello-world
```

The last command runs the application until you press Ctrl+C. It uses the command below: you can also copy it from this folder, in Bash or in PowerShell 7.

## 1. Run the application

```bash
dotnet run --project dotnet/HelloAspire.AppHost
```

The first run downloads the packages, the Redis image and, if you do not have it, the Aspire command line. When the application is ready, it prints the address of the dashboard. It runs until you press Ctrl+C:

```text
     AppHost:  HelloAspire.AppHost.csproj

   Dashboard:  http://localhost:15178/login?t=...

               Press CTRL+C to stop the AppHost and exit.
```

Open that address with the whole code at its end, which changes at every run. The dashboard lists three resources: `cache`, `apiservice` and `webfrontend`.

When all three are running, open [http://localhost:5054](http://localhost:5054), the address of `webfrontend`, and choose **Weather**. Then reload the page a few times. The first answer is not kept, because it sets a cookie. After that the numbers change every five seconds: in between, the page comes from Redis.

In the dashboard, open **Traces** and compare the `GET /weather` requests. Those that Redis answered show `cache` but not `apiservice`.

## 2. Stop it

Press Ctrl+C in the terminal. The services stop and the Redis container is removed, which can take a minute. If Windows asks `Terminate batch job (Y/N)?`, answer `Y`.

## How it works

- [AppHost.cs](dotnet/HelloAspire.AppHost/AppHost.cs) describes the application: which parts it has, what they are called, who calls whom and who has to start first.
- The site has no address and no password in its code, only the names `apiservice` and `cache`. The AppHost gives it the real ones when it starts.
- Logs, traces and metrics come from [Extensions.cs](dotnet/HelloAspire.ServiceDefaults/Extensions.cs). Each service turns them on with one line, `builder.AddServiceDefaults()`.
- All the addresses are `http`, so you do not need a development certificate.
