param location string = resourceGroup().location

var suffix = uniqueString(resourceGroup().id)

resource storage 'Microsoft.Storage/storageAccounts@2024-01-01' = {
  name: 'st${suffix}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    allowBlobPublicAccess: false
    minimumTlsVersion: 'TLS1_2'
  }
}

resource vault 'Microsoft.KeyVault/vaults@2024-11-01' = {
  name: 'kv-${suffix}'
  location: location
  properties: {
    tenantId: tenant().tenantId
    enableRbacAuthorization: true
    softDeleteRetentionInDays: 7
    sku: {
      family: 'A'
      name: 'standard'
    }
  }
}

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${suffix}'
  location: location
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-${suffix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

// built here: the image that runs the model on the endpoint
resource registry 'Microsoft.ContainerRegistry/registries@2025-04-01' = {
  name: 'cr${suffix}'
  location: location
  sku: {
    name: 'Basic'
  }
}

// The workspace uses the roles of its identity while it is being created: they must exist before.
resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: 'id-mlw-${suffix}'
  location: location
}

var workspaceRoles = [
  'b78c5d69-af96-48a3-bf8d-a8b4d589de94' // Azure AI Administrator
  '00482a5a-887f-4fb3-b363-3b7fe8e74483' // Key Vault Administrator
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe' // Storage Blob Data Contributor
  '69566ab7-960f-475b-8e7c-b3118f30c6bd' // Storage File Data Privileged Contributor
]

resource workspaceAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for role in workspaceRoles: {
    name: guid(resourceGroup().id, identity.id, role)
    properties: {
      principalId: identity.properties.principalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', role)
    }
  }
]

resource workspace 'Microsoft.MachineLearningServices/workspaces@2025-06-01' = {
  name: 'mlw-${suffix}'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identity.id}': {}
    }
  }
  properties: {
    primaryUserAssignedIdentity: identity.id
    storageAccount: storage.id
    keyVault: vault.id
    applicationInsights: insights.id
    containerRegistry: registry.id
  }
  dependsOn: [
    workspaceAccess
  ]
}

resource endpoint 'Microsoft.MachineLearningServices/workspaces/onlineEndpoints@2025-06-01' = {
  parent: workspace
  name: 'iris-${suffix}'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    authMode: 'AADToken' // no keys: Microsoft Entra ID only
  }
}

resource gateway 'Microsoft.ApiManagement/service@2024-05-01' = {
  name: 'apim-${suffix}'
  location: location
  sku: {
    name: 'Consumption'
    capacity: 0
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    publisherName: 'Samples'
    publisherEmail: 'admin@example.com' // gets the notifications of the service
  }
}

var dataScientist = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'f6c7c914-8db3-469d-8ca1-694a8f32e121'
)

// the gateway calls this endpoint, and nothing else in the workspace
resource access 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: endpoint
  name: guid(endpoint.id, gateway.id, dataScientist)
  properties: {
    principalId: gateway.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: dataScientist
  }
}

resource schema 'Microsoft.ApiManagement/service/schemas@2024-05-01' = {
  parent: gateway
  name: 'iris-request'
  properties: {
    schemaType: 'json'
    document: loadJsonContent('iris-request.json')
  }
}

resource api 'Microsoft.ApiManagement/service/apis@2024-05-01' = {
  parent: gateway
  name: 'iris'
  properties: {
    displayName: 'iris'
    path: 'iris'
    protocols: [
      'https'
    ]
    serviceUrl: replace(endpoint.properties.scoringUri, '/score', '')
  }
}

resource score 'Microsoft.ApiManagement/service/apis/operations@2024-05-01' = {
  parent: api
  name: 'score'
  properties: {
    displayName: 'score'
    method: 'POST'
    urlTemplate: '/score'
    request: {
      representations: [
        {
          contentType: 'application/json' // without it the policy rejects every request
        }
      ]
    }
  }
}

resource rules 'Microsoft.ApiManagement/service/apis/policies@2024-05-01' = {
  parent: api
  name: 'policy'
  properties: {
    format: 'rawxml'
    value: loadTextContent('policy.xml')
  }
  dependsOn: [
    schema // the policy refers to it by name
  ]
}

resource client 'Microsoft.ApiManagement/service/subscriptions@2024-05-01' = {
  parent: gateway
  name: 'iris-client'
  properties: {
    displayName: 'iris-client'
    scope: api.id
  }
}

output workspace string = workspace.name
output endpoint string = endpoint.name
output gatewayUri string = '${gateway.properties.gatewayUrl}/iris/score'
output keyUri string = '${environment().resourceManager}${substring(client.id, 1)}/listSecrets?api-version=2024-05-01'
