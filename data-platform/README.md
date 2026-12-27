# Data Platform

Azure SQL, Azure Cosmos DB and Azure Data Factory.

| Example | What it does | Time | Cost |
| --- | --- | --- | --- |
| [Cosmos DB without keys behind Azure Functions](cosmos-db-keyless-functions/) | Publishes two HTTP functions: one writes a ticket in Azure Cosmos DB, the other reads the tickets of a category. | 25 minutes | less than 1 cent |
| [Load CSV files into Azure SQL with Data Factory](data-factory-csv-to-sql/) | Uploads CSV files of orders to a storage account: Azure Data Factory copies each one into a SQL table as soon as it arrives. | 10 minutes | about 7 cents |
| [Restore an Azure SQL database to one minute earlier](azure-sql-point-in-time-restore/) | Writes one order a second to an Azure SQL database, drops the table by mistake and takes the database back to one minute earlier. | 20 minutes | about 4 cents |
| [Use Azure SQL without a password](azure-sql-passwordless/) | Creates an Azure SQL database on the free tier, then writes a table and reads it back from a console application. | 6 minutes | nothing |

All the examples are in the [main page](../README.md).
