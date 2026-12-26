# A firewall in front of an API

Puts the web application firewall of Application Gateway in front of a C# API. A program sends two normal requests and five attacks, first while the firewall only watches, then while it blocks.

- **Time:** 55 minutes, mostly waiting
- **Cost:** about 55 cents
- **Guide:** [The Application Gateway WAF in front of a .NET API: first it watches, then it blocks the attacks](https://www.extranetsrl.it/en/blog/azure-application-gateway-waf-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

Azure builds the image, with `az acr build`. Microsoft has [paused this command](https://learn.microsoft.com/azure/container-registry/container-registry-tasks-overview) on subscriptions with free credits.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs application-gateway-waf
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-waf --location westeurope
az deployment group create --resource-group rg-clone-waf --template-file registry.bicep
az acr build --registry $(az deployment group show --resource-group rg-clone-waf --name registry --query properties.outputs.registry.value --output tsv) --image orders-api:1 dotnet/OrdersApi
az deployment group create --resource-group rg-clone-waf --template-file main.bicep
```

## 2. Send the attacks while the firewall watches

```bash
dotnet run --project dotnet/WafProbe -- probe $(az deployment group show --resource-group rg-clone-waf --name main --query properties.outputs.address.value --output tsv)
```

All seven requests reach the API, which answers with the customer it received:

```text
200  normal                       {"customer":"alice","time":"2026-12-26T16:28:17.0187778Z"}
200  normal, with an apostrophe   {"customer":"O'Brien","time":"2026-12-26T16:28:17.0700742Z"}
200  SQL injection                {"customer":"' OR 1=1 --","time":"2026-12-26T16:28:17.1097575Z"}
200  SQL injection, UNION         {"customer":"1 UNION SELECT password FROM users","time":"2026-12-26T16:28:17.1472967Z"}
200  script                       {"customer":"<script>alert(1)</script>","time":"2026-12-26T16:28:17.1840031Z"}
200  path traversal               {"customer":"../../../../etc/passwd","time":"2026-12-26T16:28:17.2246845Z"}
200  command injection            {"customer":"; cat /etc/passwd","time":"2026-12-26T16:28:17.2612328Z"}
```

## 3. Block the attacks

The second command waits until the gateway has the new mode:

```bash
az network application-gateway waf-policy policy-setting update --resource-group rg-clone-waf --policy-name waf-policy --mode Prevention
az network application-gateway waf-policy wait --resource-group rg-clone-waf --name waf-policy --updated
dotnet run --project dotnet/WafProbe -- probe $(az deployment group show --resource-group rg-clone-waf --name main --query properties.outputs.address.value --output tsv)
```

The five attacks no longer reach the API. The apostrophe in O'Brien is not an attack, and that request gets through:

```text
200  normal                       {"customer":"alice","time":"2026-12-26T16:28:59.3150743Z"}
200  normal, with an apostrophe   {"customer":"O'Brien","time":"2026-12-26T16:28:59.3639469Z"}
403  SQL injection                stopped by the Application Gateway
403  SQL injection, UNION         stopped by the Application Gateway
403  script                       stopped by the Application Gateway
403  path traversal               stopped by the Application Gateway
403  command injection            stopped by the Application Gateway
```

## 4. Read which rules recognized them

```bash
dotnet run --project dotnet/WafProbe -- rules $(az deployment group show --resource-group rg-clone-waf --name main --query properties.outputs.workspace.value --output tsv)
```

The logs take a few minutes to arrive, and the program waits for them:

```text
/orders?customer=' OR 1=1 --
  942100 SQL Injection Attack Detected via libinjection
  949110 Inbound Anomaly Score Exceeded (Total Score: 5)
/orders?customer=; cat /etc/passwd
  930120 OS File Access Attempt
  932100 Remote Command Execution: Unix Command Injection
  932160 Remote Command Execution: Unix Shell Code Found
  949110 Inbound Anomaly Score Exceeded (Total Score: 15)
/orders?customer=<script>alert(1)</script>
  941100 XSS Attack Detected via libinjection
  941110 XSS Filter - Category 1: Script Tag Vector
  941160 NoScript XSS InjectionChecker: HTML Injection
  949110 Inbound Anomaly Score Exceeded (Total Score: 15)
...
```

## 5. Delete everything

```bash
az group delete --name rg-clone-waf --yes
```

The command takes about 25 minutes, because Azure is slow to delete a Container Apps environment.

Do not leave the gateway on: it costs about 50 cents an hour, and a started hour counts as a whole one.

Azure adds a free [Network Watcher](https://learn.microsoft.com/azure/network-watcher/network-watcher-overview) to every region where you create a network, in the group `NetworkWatcherRG`. It stays there after this command.

## How it works

- Microsoft writes the rules. Each rule that recognizes something adds points to the request. At 5 points, rule 949110 stops it.
- In detection mode the firewall only writes to the logs. Start there with an API of yours: you see whether it would also stop good requests.
- Container Apps answers only to its own name, so the gateway calls the app with that name (`pickHostNameFromBackendAddress` in [main.bicep](main.bicep)). At that address the app also answers without the firewall. In production, let only the gateway reach it.
- There are two Bicep files because the image must be in the registry before the app starts. [registry.bicep](registry.bicep) creates the registry and the identity that reads the image.
