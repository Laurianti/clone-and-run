param location string = resourceGroup().location

var name = 'foundry-${uniqueString(resourceGroup().id)}'

resource foundry 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: name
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
    customSubDomainName: name
    disableLocalAuth: true // no keys: Microsoft Entra ID only
  }
}

// the training runs in this project
resource project 'Microsoft.CognitiveServices/accounts/projects@2025-06-01' = {
  parent: foundry
  name: 'samples'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {}
}

var foundryUser = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '53ca6127-db72-4b80-b1b0-d745d6d5456d'
)

resource access 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: foundry
  name: guid(foundry.id, deployer().objectId, foundryUser)
  properties: {
    principalId: deployer().objectId // whoever runs the deployment
    roleDefinitionId: foundryUser
  }
}

output project string = 'https://${foundry.name}.services.ai.azure.com/api/projects/${project.name}'
output endpoint string = 'https://${foundry.name}.services.ai.azure.com/openai/v1'
output trainings string = 'https://${foundry.name}.services.ai.azure.com/openai/v1/fine_tuning/jobs'
