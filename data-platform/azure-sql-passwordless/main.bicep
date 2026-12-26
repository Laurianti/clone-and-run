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
}

resource firewall 'Microsoft.Sql/servers/firewallRules@2025-01-01' = {
  parent: server
  name: 'my-computer'
  properties: {
    startIpAddress: clientIp
    endIpAddress: clientIp
  }
}

resource database 'Microsoft.Sql/servers/databases@2025-01-01' = {
  parent: server
  name: 'shop'
  location: location
  sku: {
    name: 'GP_S_Gen5_2'
    tier: 'GeneralPurpose'
  }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause' // at the end of the free amount the database stops, with no charges
    requestedBackupStorageRedundancy: 'Local'
  }
}

output server string = server.properties.fullyQualifiedDomainName
