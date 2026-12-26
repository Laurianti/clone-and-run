param location string = resourceGroup().location

@allowed(['free', 'basic'])
param searchSku string = 'free'

var suffix = uniqueString(resourceGroup().id)

resource search 'Microsoft.Search/searchServices@2025-05-01' = {
  name: 'search-${suffix}'
  location: location
  sku: {
    name: searchSku
  }
  properties: {
    disableLocalAuth: true // no keys: Microsoft Entra ID only
    semanticSearch: 'free' // 1,000 questions a month
  }
}

resource foundry 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: 'foundry-${suffix}'
  location: location
  kind: 'AIServices'
  sku: {
    name: 'S0'
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    allowProjectManagement: true
    customSubDomainName: 'foundry-${suffix}'
    disableLocalAuth: true
  }
}

// turns texts and questions into vectors
resource embeddings 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = {
  parent: foundry
  name: 'text-embedding-3-small'
  sku: {
    name: 'GlobalStandard'
    capacity: 100 // thousands of tokens per minute
  }
  properties: {
    model: {
      format: 'OpenAI'
      name: 'text-embedding-3-small'
      version: '1'
    }
  }
}

// writes the answers
resource chat 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = {
  parent: foundry
  name: 'gpt-5.4-mini'
  sku: {
    name: 'GlobalStandard'
    capacity: 50
  }
  properties: {
    model: {
      format: 'OpenAI'
      name: 'gpt-5.4-mini'
      version: '2026-03-17'
    }
  }
  dependsOn: [
    embeddings // the account accepts one change at a time
  ]
}

// lets you open the resource on ai.azure.com
resource project 'Microsoft.CognitiveServices/accounts/projects@2025-06-01' = {
  parent: foundry
  name: 'samples'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {}
  dependsOn: [
    chat
  ]
}

func role(id string) string => subscriptionResourceId('Microsoft.Authorization/roleDefinitions', id)

var foundryUser = role('53ca6127-db72-4b80-b1b0-d745d6d5456d')
var searchRoles = [
  role('7ca78c08-252a-4471-8644-bb5ff32d4ba0') // Search Service Contributor: creates the index
  role('8ebe5a00-799e-43f5-93ac-243d3dce84a7') // Search Index Data Contributor: writes and reads the documents
]

resource modelAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: foundry
  name: guid(foundry.id, deployer().objectId, foundryUser)
  properties: {
    principalId: deployer().objectId // whoever runs the deployment
    roleDefinitionId: foundryUser
  }
}

resource searchAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for searchRole in searchRoles: {
    scope: search
    name: guid(search.id, deployer().objectId, searchRole)
    properties: {
      principalId: deployer().objectId
      roleDefinitionId: searchRole
    }
  }
]

output search string = 'https://${search.name}.search.windows.net'
output models string = 'https://${foundry.name}.services.ai.azure.com/openai/v1'
