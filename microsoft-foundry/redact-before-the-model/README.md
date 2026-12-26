# Hide personal data before the model reads a document

Asks `gpt-5-mini` to summarise a letter without showing it the personal data. Azure Language finds the data, the program puts placeholders such as `[PERSON_1]` in its place, and the real data goes back into the answer on your computer.

- **Time:** 5 to 15 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [Anonymise a document before handing it to an AI model, from .NET](https://www.extranetsrl.it/en/blog/anonimizzare-documenti-prima-dell-ia-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs redact-before-the-model
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-redact --location swedencentral
az deployment group create --resource-group rg-clone-redact --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-redact --name main --query properties.outputs.endpoint.value --output tsv) document.txt
```

First you see [document.txt](document.txt) as the model receives it, then the answer of the model, then the same answer with the real data. The words of the answer change at every run:

```text
Items replaced: 11

[COMPANY_2]
Claims Office

My name is [PERSON_1]. I was born in Bristol on [DATE_2] and my National
Insurance number is [NATIONALINSURANCE_1]. I live at [ADDRESS_1].
You can call me on [PHONE_1] or write to [EMAIL_1].
...

--- the model's answer ---

[PERSON_1] (of [ADDRESS_1]; born [DATE_2]; NI [NATIONALINSURANCE_1]; contact [PHONE_1]/[EMAIL_1]) writes to [COMPANY_2] Claims Office.
They ask for a refund of accident costs from [DATE_1] totalling 1,240.50 pounds, enclosing invoice 2026/417 from [COMPANY_1] and a report by officer [PERSON_2].
They request payment to account [IBAN_1], which is in their name.

--- answer with the data put back ---

Mark Bennett (of 14 Harbour Street, Bristol BS1 9ZZ; born 12 March 1981; NI AB 12 34 56 C; contact 07700 900123/mark.bennett@example.com) writes to Northwind Insurance Claims Office.
They ask for a refund of accident costs from 3 October 2026 totalling 1,240.50 pounds, enclosing invoice 2026/417 from Riverside Motors Ltd and a report by officer Laura Green.
They request payment to account GB82 WEST 1234 5698 7654 32, which is in their name.
```

People, places and codes in the letter are invented.

A new role or a new deployment can take a few minutes to work. If you get error 401, 403 or 404, wait a minute and run the program again.

## 3. Delete everything

```bash
az group delete --name rg-clone-redact --yes
```

Azure keeps a deleted Foundry resource for 48 hours. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [main.bicep](main.bicep) creates one Foundry resource, which gives you both Azure Language and the model. The program needs one address and you need one role.
- The list at the top of [Program.cs](dotnet/Program.cs) says what becomes a placeholder. The rest reaches the model: here, the amount and the invoice number.
- The same text always gets the same placeholder, so the model knows that the name in the letter and the name in the signature are one person.
- Azure Language does not find everything. `Bristol` stays in the letter, because the service finds cities only in its preview version. A National Insurance number without its last letter is not recognised either. Check the result on your own documents before you rely on it.
