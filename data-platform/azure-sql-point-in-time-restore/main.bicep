param location string = resourceGroup().location

@description('Public IPv4 address of your computer: the only one that can reach the server.')
param clientIp string

resource server 'Microsoft.Sql/servers@2025-01-01' = {
  name: 'sql-${uniqueString(resourceGroup().id)}'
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

  resource orders 'databases' = {
    name: 'orders'
    location: location
    sku: {
      name: 'HS_S_Gen5_2' // Hyperscale, serverless: it can be restored right after its creation
      tier: 'Hyperscale'
    }
    properties: {
      minCapacity: json('0.5')
      highAvailabilityReplicaCount: 0
      requestedBackupStorageRedundancy: 'Local'
    }
  }
}

// an address, not a resource ID: Git Bash on Windows rewrites values that start with a slash
output database string = uri(environment().resourceManager, server::orders.id)
