param location string = resourceGroup().location

@description('Public IPv4 address of your computer: the database lets it in.')
param clientIp string

// one name for the three resources that need a unique one
var name = 'orders${uniqueString(resourceGroup().id)}'

resource storage 'Microsoft.Storage/storageAccounts@2025-08-01' = {
  name: name
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    allowSharedKeyAccess: false // no keys: Microsoft Entra ID only
    allowBlobPublicAccess: false
    minimumTlsVersion: 'TLS1_2'
  }

  resource blobs 'blobServices' = {
    name: 'default'

    resource incoming 'containers' = {
      name: 'incoming'
    }
  }
}

resource server 'Microsoft.Sql/servers@2025-01-01' = {
  name: name
  location: location
  properties: {
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true // no passwords: Microsoft Entra ID only
      principalType: 'User'
      login: deployer().userPrincipalName // whoever runs the deployment
      sid: deployer().objectId
      tenantId: deployer().tenantId
    }
  }

  resource myComputer 'firewallRules' = {
    name: 'my-computer'
    properties: {
      startIpAddress: clientIp
      endIpAddress: clientIp
    }
  }

  // Data Factory connects from inside Azure: 0.0.0.0 stands for every Azure address
  resource azure 'firewallRules' = {
    name: 'azure-services'
    properties: {
      startIpAddress: '0.0.0.0'
      endIpAddress: '0.0.0.0'
    }
  }

  resource database 'databases' = {
    name: 'orders'
    location: location
    sku: {
      name: 'Basic'
      tier: 'Basic'
    }
    properties: {
      requestedBackupStorageRedundancy: 'Local'
    }
  }
}

resource factory 'Microsoft.DataFactory/factories@2018-06-01' = {
  name: name
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {}

  resource storageOrders 'linkedservices' = {
    name: 'storage_orders'
    properties: {
      type: 'AzureBlobStorage'
      typeProperties: {
        serviceEndpoint: storage.properties.primaryEndpoints.blob
        accountKind: storage.kind
      }
    }
  }

  resource sqlOrders 'linkedservices' = {
    name: 'sql_orders'
    properties: {
      type: 'AzureSqlDatabase'
      typeProperties: {
        server: server.properties.fullyQualifiedDomainName
        database: server::database.name
        encrypt: 'mandatory'
        trustServerCertificate: false
        authenticationType: 'SystemAssignedManagedIdentity'
      }
    }
  }

  resource ordersFile 'datasets' = {
    name: 'orders_file'
    properties: {
      type: 'DelimitedText'
      linkedServiceName: {
        type: 'LinkedServiceReference'
        referenceName: storageOrders.name
      }
      parameters: {
        fileName: {
          type: 'String'
        }
      }
      typeProperties: {
        location: {
          type: 'AzureBlobStorageLocation'
          container: storage::blobs::incoming.name
          fileName: '@dataset().fileName'
        }
        columnDelimiter: ','
        firstRowAsHeader: true
      }
    }
  }

  resource ordersTable 'datasets' = {
    name: 'orders_table'
    properties: {
      type: 'AzureSqlTable'
      linkedServiceName: {
        type: 'LinkedServiceReference'
        referenceName: sqlOrders.name
      }
      typeProperties: {
        schema: 'dbo'
        table: 'Orders'
      }
    }
  }

  resource copyOrders 'pipelines' = {
    name: 'copy_orders'
    properties: {
      parameters: {
        fileName: {
          type: 'String'
        }
      }
      activities: [
        {
          name: 'copy'
          type: 'Copy'
          inputs: [
            {
              type: 'DatasetReference'
              referenceName: ordersFile.name
              parameters: {
                fileName: '@pipeline().parameters.fileName'
              }
            }
          ]
          outputs: [
            {
              type: 'DatasetReference'
              referenceName: ordersTable.name
            }
          ]
          typeProperties: {
            source: {
              type: 'DelimitedTextSource'
            }
            sink: {
              type: 'AzureSqlSink'
              writeBehavior: 'upsert' // an order already in the table is updated, not added twice
              upsertSettings: {
                keys: [
                  'Number'
                ]
              }
            }
          }
        }
      ]
    }
  }

  resource newOrdersFile 'triggers' = {
    name: 'new_orders_file'
    properties: {
      type: 'BlobEventsTrigger'
      typeProperties: {
        scope: storage.id
        events: [
          'Microsoft.Storage.BlobCreated'
        ]
        blobPathBeginsWith: '/${storage::blobs::incoming.name}/blobs/'
        blobPathEndsWith: '.csv'
        ignoreEmptyBlobs: true
      }
      pipelines: [
        {
          pipelineReference: {
            type: 'PipelineReference'
            referenceName: copyOrders.name
          }
          parameters: {
            fileName: '@triggerBody().fileName'
          }
        }
      ]
    }
  }
}

var readBlobs = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '2a2b9908-6ea1-4ae2-8e65-a410df84e7d1' // Storage Blob Data Reader
)

resource factoryAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, factory.id, readBlobs)
  properties: {
    principalId: factory.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: readBlobs
  }
}

var writeBlobs = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe' // Storage Blob Data Contributor
)

resource myAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, deployer().objectId, writeBlobs)
  properties: {
    principalId: deployer().objectId
    roleDefinitionId: writeBlobs
  }
}

// an address, not a resource ID: Git Bash on Windows rewrites values that start with a slash
output factory string = uri(environment().resourceManager, factory.id)
