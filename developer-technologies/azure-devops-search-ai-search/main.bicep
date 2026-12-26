param location string = resourceGroup().location

@allowed(['free', 'basic'])
param searchSku string = 'free'

resource search 'Microsoft.Search/searchServices@2025-05-01' = {
  name: 'search-${uniqueString(resourceGroup().id)}'
  location: location
  sku: {
    name: searchSku
  }
  properties: {
    disableLocalAuth: true // no keys: Microsoft Entra ID only
  }
}

func role(id string) string => subscriptionResourceId('Microsoft.Authorization/roleDefinitions', id)

var searchRoles = [
  role('7ca78c08-252a-4471-8644-bb5ff32d4ba0') // Search Service Contributor: creates the index
  role('8ebe5a00-799e-43f5-93ac-243d3dce84a7') // Search Index Data Contributor: writes and reads the documents
]

resource access 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for searchRole in searchRoles: {
    scope: search
    name: guid(search.id, deployer().objectId, searchRole)
    properties: {
      principalId: deployer().objectId // whoever runs the deployment
      roleDefinitionId: searchRole
    }
  }
]

output search string = 'https://${search.name}.search.windows.net'
