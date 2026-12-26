# Versions, soft delete and immutability on Azure Storage

Overwrites a file on Azure Storage, deletes it, deletes its container, and recovers it every time. Then it tries to change and delete an invoice that has a retention of one day, and the storage refuses.

- **Time:** 5 minutes
- **Cost:** less than 1 cent
- **Guide:** [Versions, soft delete and immutability on Azure Storage, tested from .NET](https://www.extranetsrl.it/en/blog/azure-storage-versioni-immutabilita-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs storage-immutability
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-storage-immutability --location swedencentral
az deployment group create --resource-group rg-clone-storage-immutability --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-storage-immutability --name main --query properties.outputs.endpoint.value --output tsv)
```

```text
Overwrite a file by mistake, then restore it
  written contract.txt, version 2026-12-26T15:11:50.3632955Z
  written contract.txt, version 2026-12-26T15:11:50.5070661Z
  restored contract.txt from 2026-12-26T15:11:50.3632955Z, new version 2026-12-26T15:11:50.7656506Z
  2026-12-26T15:11:50.3632955Z previous: Price: 100 euro
  2026-12-26T15:11:50.5070661Z previous: Price: 1000 euro
  2026-12-26T15:11:50.7656506Z current: Price: 100 euro
Delete the file, then recover it
  deleted contract.txt
  2026-12-26T15:11:50.3632955Z previous: Price: 100 euro
  2026-12-26T15:11:50.5070661Z previous: Price: 1000 euro
  2026-12-26T15:11:50.7656506Z previous: Price: 100 euro
  restored contract.txt from 2026-12-26T15:11:50.7656506Z, new version 2026-12-26T15:11:51.8994107Z
Delete the whole container, then recover it
  deleted the container documents
  recovered the container documents
  2026-12-26T15:11:50.3632955Z previous: Price: 100 euro
  2026-12-26T15:11:50.5070661Z previous: Price: 1000 euro
  2026-12-26T15:11:50.7656506Z previous: Price: 100 euro
  2026-12-26T15:11:51.8994107Z current: Price: 100 euro
Write an invoice, then try to change it and to delete it
  written invoice.txt, version 2026-12-26T15:12:23.1231662Z
  refused: 409 BlobImmutableDueToPolicy
  refused: 409 BlobImmutableDueToPolicy
  2026-12-26T15:12:23.1231662Z current: Invoice 2026/001: 100 euro
```

A new role can take a few minutes to work. If you get error 403, wait a minute and run the program again.

## 3. Delete everything

```bash
az group delete --name rg-clone-storage-immutability --yes
```

## How it works

- [main.bicep](main.bicep) turns on versions and soft delete, creates the containers `documents` and `archive`, and gives you a role on the files. The role goes to whoever runs the deployment.
- A restore is one more write. [Program.cs](dotnet/Program.cs) reads the old version and writes its content again, so the wrong version stays among the previous ones.
- A container that you delete cannot come back at once. The program tries every 5 seconds until the deletion has finished: it takes 30 to 45 seconds.
- The retention on `archive` is not locked: the invoice is protected, but you can still delete the group. A locked retention can no longer be removed, so do not lock it for a test.
