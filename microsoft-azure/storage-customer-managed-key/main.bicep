param location string = resourceGroup().location

resource vault 'Microsoft.KeyVault/vaults@2025-05-01' = {
  name: 'kv-${uniqueString(resourceGroup().id)}'
  location: location
  properties: {
    tenantId: tenant().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enablePurgeProtection: true // a storage account accepts a key only from a vault with this protection
    softDeleteRetentionInDays: 7
  }
}

resource key 'Microsoft.KeyVault/vaults/keys@2025-05-01' = {
  parent: vault
  name: 'storage-key'
  properties: {
    kty: 'RSA'
    keySize: 2048
  }
}

// the storage account reads the key with this identity
resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: 'id-storage'
  location: location
}

var keyVaultCryptoServiceEncryptionUser = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'e147488a-f6f5-4113-8e2d-b22465e65bf6'
)

resource storageOnKey 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, identity.id, keyVaultCryptoServiceEncryptionUser)
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: keyVaultCryptoServiceEncryptionUser
  }
}

// the role above can take a few minutes to work
@retryOn(['KeyVaultAuthenticationFailure'], 30)
resource storage 'Microsoft.Storage/storageAccounts@2025-06-01' = {
  name: 'st${uniqueString(resourceGroup().id)}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identity.id}': {}
    }
  }
  properties: {
    allowSharedKeyAccess: false // no keys: Microsoft Entra ID only
    encryption: {
      keySource: 'Microsoft.Keyvault'
      identity: {
        userAssignedIdentity: identity.id
      }
      keyvaultproperties: {
        keyvaulturi: vault.properties.vaultUri
        keyname: key.name
      }
    }
  }
  dependsOn: [
    storageOnKey
  ]
}

var keyVaultCryptoOfficer = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '14b46e9e-c2b7-41b4-b07b-48a6ebf60603'
)

resource deployerOnKey 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, deployer().objectId, keyVaultCryptoOfficer)
  properties: {
    principalId: deployer().objectId // whoever runs the deployment
    roleDefinitionId: keyVaultCryptoOfficer
  }
}

var blobDataContributor = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
)

resource deployerOnFiles 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, deployer().objectId, blobDataContributor)
  properties: {
    principalId: deployer().objectId
    roleDefinitionId: blobDataContributor
  }
}

output storageAddress string = storage.properties.primaryEndpoints.blob
output vaultAddress string = vault.properties.vaultUri
