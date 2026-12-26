# Read telemetry from an IoT hub

Registers a device on a free Azure IoT hub, sends temperature and humidity from a simulated device and reads them with a second program.

- **Time:** 8 minutes
- **Cost:** nothing
- **Guide:** [An Azure IoT hub read from .NET, with the Raspberry Pi simulator](https://www.extranetsrl.it/en/blog/azure-iot-hub-simulatore-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs iot-hub-telemetry
```

The last command waits for Enter, then creates the resources and runs the two programs. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-iot-hub --location westeurope
az deployment group create --resource-group rg-clone-iot-hub --template-file main.bicep
```

A subscription can have only one free hub. If you already have one, Azure answers `Max number of Iot Hubs exceeded for sku = Free`. Then add `--parameters sku=B1` to the second command above, in this file, and start again. That hub costs about 35 cents a day.

## 2. Send telemetry from the simulated device

```bash
dotnet run --project dotnet/Device -- $(az deployment group show --resource-group rg-clone-iot-hub --name main --query properties.outputs.hostName.value --output tsv)
```

The program registers the device `raspberry-01`, then sends ten messages, one every two seconds:

```text
raspberry-01 is registered on the hub.

message  1 sent  32.0 C  70.1 %
message  2 sent  23.4 C  61.2 %
message  3 sent  27.3 C  75.8 %
...
message 10 sent  24.9 C  79.6 %
```

A new role can take a few minutes to work. If you get error 401 or 403, wait a minute and run the program again.

## 3. Read the telemetry

```bash
dotnet run --project dotnet/Reader -- $(az deployment group show --resource-group rg-clone-iot-hub --name main --query properties.outputs.hub.value --output tsv)
```

It reads all the messages that the hub has kept, and stops when nothing new arrives for ten seconds:

```text
Reading the hub's built-in endpoint.

raspberry-01  32.0 C  70.1 %
raspberry-01  23.4 C  61.2 %
raspberry-01  27.3 C  75.8 %
...
raspberry-01  24.9 C  79.6 %

No more messages.
```

## 4. Delete everything

```bash
az group delete --name rg-clone-iot-hub --yes
```

## How it works

- [main.bicep](main.bicep) creates the hub and the role that lets you register devices. The role goes to whoever runs the deployment.
- A device does not sign in with Microsoft Entra ID: it has a key of its own, which the hub generates. [Device/Program.cs](dotnet/Device/Program.cs) reads it and keeps it in memory. A real device would keep it in a safe place, or use a certificate.
- The hub keeps the messages for one day in an endpoint that is compatible with Event Hubs. [Reader/Program.cs](dotnet/Reader/Program.cs) reads it with the Event Hubs library. This endpoint accepts keys only: the program asks Azure for one with your sign-in, and does not write it anywhere.
- The name of the device is not in the message. The hub adds it, and that is the name to trust.
