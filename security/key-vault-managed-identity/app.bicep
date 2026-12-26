param location string = resourceGroup().location
param canReadSecrets bool = false

resource vault 'Microsoft.KeyVault/vaults@2025-05-01' existing = {
  name: 'kv-${uniqueString(resourceGroup().id)}'
}

resource registry 'Microsoft.ContainerRegistry/registries@2025-04-01' existing = {
  name: 'acr${uniqueString(resourceGroup().id)}'
}

resource environment 'Microsoft.App/managedEnvironments@2025-07-01' existing = {
  name: 'cae-vault'
}

resource app 'Microsoft.App/containerApps@2025-07-01' = {
  name: 'ca-vault'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    environmentId: environment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
      }
      registries: [
        {
          server: registry.properties.loginServer
          identity: 'system-environment'
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'vault-demo'
          image: '${registry.properties.loginServer}/vault-demo:1.0'
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              name: 'VAULT_URL'
              value: vault.properties.vaultUri
            }
          ]
        }
      ]
    }
  }
}

var keyVaultSecretsUser = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '4633458b-17de-408a-b874-0445c86b69e6'
)

resource appOnSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (canReadSecrets) {
  scope: vault
  name: guid(vault.id, app.id, keyVaultSecretsUser)
  properties: {
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: keyVaultSecretsUser
  }
}

output address string = 'https://${app.properties.configuration.ingress.fqdn}/secret'
