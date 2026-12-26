# Encrypt a storage account with your own key

Creates a storage account encrypted with your own key, kept in Azure Key Vault. The program turns the key off until the storage stops serving a file, then turns it on again until the file comes back.

- **Time:** 30 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [A storage account encrypted with your own key in Key Vault: turning it off and on again, from .NET](https://www.extranetsrl.it/en/blog/azure-storage-chiave-gestita-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

The template needs Bicep 0.45.6 or later. If yours is older, run `az bicep upgrade`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs storage-customer-managed-key
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-storage-customer-managed-key --location swedencentral
az deployment group create --resource-group rg-clone-storage-customer-managed-key --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-storage-customer-managed-key --name main --query properties.outputs.storageAddress.value --output tsv) $(az deployment group show --resource-group rg-clone-storage-customer-managed-key --name main --query properties.outputs.vaultAddress.value --output tsv)
```

```text
16:34:01 read: Written with a key of my own
16:34:01 key turned off
16:43:55 refused: 403 KeyVaultEncryptionKeyNotFound
16:43:55 key turned on
16:53:58 read: Written with a key of my own
```

The storage account takes from 2 to 10 minutes to notice each change.

A new role can take a few minutes to work. If you get error 403 right after the start, wait a minute and run the program again.

## 3. Delete everything

```bash
az group delete --name rg-clone-storage-customer-managed-key --yes
```

Azure keeps a deleted Key Vault for 7 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- The storage account reads the key with a managed identity, which has the role Key Vault Crypto Service Encryption User. In [main.bicep](main.bicep), `@retryOn` repeats the creation of the storage account until the new role works.
- A storage account accepts a key only from a Key Vault with purge protection. This is why nobody can empty the deleted Key Vault before the 7 days.
- Your role on the files never changes. The storage refuses because it cannot decrypt the file without the key.
- Turning the key off does not touch the data: with the key on again, the file is as it was.
