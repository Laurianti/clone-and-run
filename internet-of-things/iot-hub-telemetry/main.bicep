param location string = resourceGroup().location

@description('F1 is free, but a subscription can have only one. B1 is the cheapest of the others.')
param sku string = 'F1'

resource hub 'Microsoft.Devices/IotHubs@2023-06-30' = {
  name: 'iot-${uniqueString(resourceGroup().id)}'
  location: location
  sku: {
    name: sku
    capacity: 1
  }
}

var registryContributor = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '4ea46cd5-c1b2-4a8e-910b-273211f9ce47' // IoT Hub Registry Contributor
)

resource access 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: hub
  name: guid(hub.id, deployer().objectId, registryContributor)
  properties: {
    principalId: deployer().objectId // whoever runs the deployment
    roleDefinitionId: registryContributor
  }
}

output hostName string = hub.properties.hostName
// an address, not a resource ID: Git Bash on Windows rewrites values that start with a slash
output hub string = uri(environment().resourceManager, hub.id)
