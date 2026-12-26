# Run a transformer in the browser

Runs a small transformer in the browser, in C#, with Blazor WebAssembly: no server computes the answers. The model reads a date in free form, in English or in Italian, and rewrites it as `yyyy-MM-dd`. First you run the page on your computer, then you can publish it on Azure Static Web Apps.

- **Time:** 5 minutes
- **Cost:** nothing
- **Guide:** [A transformer that runs in the browser, without a server: hand-written C#, Blazor WebAssembly and Azure Static Web Apps](https://www.extranetsrl.it/en/blog/transformer-browser-blazor/)

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. To publish the page you also need an Azure subscription, the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and [Node.js](https://nodejs.org/en/download) 18 or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs transformer-blazor
```

The last command waits for Enter, then runs the page on your computer until you press Ctrl+C. After that it creates the resources and publishes the page. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7. To see the page without Azure, the command of step 1 is enough.

## 1. Run the page on your computer

```bash
dotnet run --project dotnet
```

The first build downloads about 45 MB of packages. When the program says `Now listening on`, open [http://localhost:5235](http://localhost:5235) and press **Rewrite**. Then try other dates, for example these:

```text
Monday, 1 June 2026    2026-06-01
December 21, 2026      2026-12-21
7/3/75                 1975-03-07
21 dic. 2026           2026-12-21
31/02/2026             2026-02-31, not an existing date
```

Stop the program with Ctrl+C. The next steps publish the page on the internet.

## 2. Create the resources

```bash
az group create --name rg-clone-transformer-blazor --location westeurope
az deployment group create --resource-group rg-clone-transformer-blazor --template-file main.bicep
```

## 3. Publish the page

```bash
dotnet publish dotnet --configuration Release --output publish
npx --yes @azure/static-web-apps-cli@2.1.0 deploy publish/wwwroot --env production --deployment-token $(az staticwebapp secrets list --resource-group rg-clone-transformer-blazor --name $(az deployment group show --resource-group rg-clone-transformer-blazor --name main --query properties.outputs.name.value --output tsv) --query properties.apiKey --output tsv)
```

The second command reads the deployment token of the site and gives it to the publishing tool of Static Web Apps. The first time, `npx` downloads the tool: about 90 MB. At the end the tool prints the address of the page:

```text
Project deployed to https://kind-moss-0be286a03.4.azurestaticapps.net
```

The published page is faster than the one of step 1, because it runs without the support for debugging: a date takes about 50 milliseconds instead of 300.

## 4. Delete everything

```bash
az group delete --name rg-clone-transformer-blazor --yes
rm -r publish
```

## How it works

- [TinyTransformer.cs](dotnet/TinyTransformer.cs) computes the model with arrays of numbers and nothing else, because TorchSharp does not run in a browser. In the guide the two give the same answers on 20,000 dates.
- The model is `dotnet/wwwroot/model.bin`, 448 KB. The browser downloads it with the page and computes every answer by itself, so the dates you write do not leave your computer.
- The answer comes one character at a time. For each new character the program computes one position and keeps the numbers of the previous ones, as large language models do.
- The example [transformer-torchsharp](../transformer-torchsharp) trains this model. To use one of yours, copy its `model.dat` over `dotnet/wwwroot/model.bin`.
