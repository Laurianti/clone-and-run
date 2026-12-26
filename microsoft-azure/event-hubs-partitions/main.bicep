param location string = resourceGroup().location

var suffix = uniqueString(resourceGroup().id)

resource namespace 'Microsoft.EventHub/namespaces@2024-01-01' = {
  name: 'evhns-${suffix}'
  location: location
  sku: {
    name: 'Standard' // Basic allows one consumer group only
    tier: 'Standard'
    capacity: 1
  }
  properties: {
    disableLocalAuth: true // no keys: Microsoft Entra ID only
    minimumTlsVersion: '1.2'
  }

  resource orders 'eventhubs' = {
    name: 'orders'
    properties: {
      partitionCount: 4
      retentionDescription: {
        cleanupPolicy: 'Delete'
        retentionTimeInHours: 1
      }
    }

    resource billing 'consumergroups' = {
      name: 'billing'
    }
  }
}

resource storage 'Microsoft.Storage/storageAccounts@2025-01-01' = {
  name: 'st${suffix}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    minimumTlsVersion: 'TLS1_2'
  }

  resource blobs 'blobServices' = {
    name: 'default'

    resource checkpoints 'containers' = {
      name: 'checkpoints'
    }
  }
}

// Azure Event Hubs Data Sender, Azure Event Hubs Data Receiver
var eventHubsRoles = [
  '2b629674-e913-4c01-ae53-ef4638d8f975'
  'a638d3c7-ab3a-418d-83e6-5f17a39d4fde'
]

resource eventHubsAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for role in eventHubsRoles: {
    scope: namespace
    name: guid(namespace.id, deployer().objectId, role)
    properties: {
      principalId: deployer().objectId // whoever runs the deployment
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', role)
    }
  }
]

var storageBlobDataContributor = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
)

resource storageAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, deployer().objectId, storageBlobDataContributor)
  properties: {
    principalId: deployer().objectId
    roleDefinitionId: storageBlobDataContributor
  }
}

output namespace string = namespace.name
output storage string = storage.name
