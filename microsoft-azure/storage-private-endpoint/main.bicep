param location string = resourceGroup().location

var suffix = uniqueString(resourceGroup().id)

resource network 'Microsoft.Network/virtualNetworks@2025-01-01' = {
  name: 'vnet-notes'
  location: location
  properties: {
    addressSpace: {
      addressPrefixes: [
        '10.0.0.0/16'
      ]
    }
    subnets: [
      {
        name: 'default'
        properties: {
          addressPrefix: '10.0.0.0/24'
        }
      }
      {
        name: 'functions'
        properties: {
          addressPrefix: '10.0.1.0/24'
          delegations: [
            {
              name: 'flex-consumption'
              properties: {
                serviceName: 'Microsoft.App/environments'
              }
            }
          ]
        }
      }
    ]
  }

  resource default 'subnets' existing = {
    name: 'default'
  }

  resource functions 'subnets' existing = {
    name: 'functions'
  }
}

// the storage account of the notes: closed to the internet
resource notes 'Microsoft.Storage/storageAccounts@2025-06-01' = {
  name: 'stnotes${suffix}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    publicNetworkAccess: 'Disabled'
    allowSharedKeyAccess: false // no keys: Microsoft Entra ID only
  }
}

resource endpoint 'Microsoft.Network/privateEndpoints@2025-01-01' = {
  name: 'pe-notes'
  location: location
  properties: {
    subnet: {
      id: network::default.id
    }
    privateLinkServiceConnections: [
      {
        name: 'blob'
        properties: {
          privateLinkServiceId: notes.id
          groupIds: [
            'blob'
          ]
        }
      }
    ]
  }

  // writes the address of the endpoint in the private zone
  resource record 'privateDnsZoneGroups' = {
    name: 'default'
    properties: {
      privateDnsZoneConfigs: [
        {
          name: 'blob'
          properties: {
            privateDnsZoneId: zone.id
          }
        }
      ]
    }
  }
}

resource zone 'Microsoft.Network/privateDnsZones@2024-06-01' = {
  name: 'privatelink.blob.${environment().suffixes.storage}'
  location: 'global'

  resource link 'virtualNetworkLinks' = {
    name: 'vnet-notes'
    location: 'global'
    properties: {
      registrationEnabled: false
      virtualNetwork: {
        id: network.id
      }
    }
  }
}

// a second storage account, for the code of the functions: publishing writes there from outside the network
resource code 'Microsoft.Storage/storageAccounts@2025-06-01' = {
  name: 'stcode${suffix}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    allowSharedKeyAccess: false
  }

  resource blobs 'blobServices' = {
    name: 'default'

    resource packages 'containers' = {
      name: 'packages'
    }
  }
}

resource plan 'Microsoft.Web/serverfarms@2025-03-01' = {
  name: 'plan-${suffix}'
  location: location
  kind: 'functionapp'
  sku: {
    name: 'FC1'
    tier: 'FlexConsumption'
  }
  properties: {
    reserved: true // Linux
  }
}

resource app 'Microsoft.Web/sites@2025-03-01' = {
  name: 'func-${suffix}'
  location: location
  kind: 'functionapp,linux'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    virtualNetworkSubnetId: network::functions.id
    siteConfig: {
      appSettings: [
        {
          name: 'AzureWebJobsStorage__accountName'
          value: code.name
        }
        {
          name: 'NotesStorageUrl'
          value: notes.properties.primaryEndpoints.blob
        }
      ]
    }
    functionAppConfig: {
      runtime: {
        name: 'dotnet-isolated'
        version: '10.0'
      }
      scaleAndConcurrency: {
        instanceMemoryMB: 2048
        maximumInstanceCount: 40
      }
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${code.properties.primaryEndpoints.blob}${code::blobs::packages.name}'
          authentication: {
            type: 'SystemAssignedIdentity'
          }
        }
      }
    }
  }

  // no passwords for publishing either
  resource ftp 'basicPublishingCredentialsPolicies' = {
    name: 'ftp'
    properties: {
      allow: false
    }
  }

  resource scm 'basicPublishingCredentialsPolicies' = {
    name: 'scm'
    properties: {
      allow: false
    }
  }
}

var storageBlobDataOwner = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
)

resource appOnCode 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: code
  name: guid(code.id, app.id, storageBlobDataOwner)
  properties: {
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: storageBlobDataOwner
  }
}

var storageBlobDataContributor = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
)

resource appOnNotes 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: notes
  name: guid(notes.id, app.id, storageBlobDataContributor)
  properties: {
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: storageBlobDataContributor
  }
}

// the same role for you: what stops your computer is the network, not a missing role
resource deployerOnNotes 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: notes
  name: guid(notes.id, deployer().objectId, storageBlobDataContributor)
  properties: {
    principalId: deployer().objectId
    roleDefinitionId: storageBlobDataContributor
  }
}

output storageAddress string = notes.properties.primaryEndpoints.blob
output app string = app.name
output address string = 'https://${app.properties.defaultHostName}/api/notes'
