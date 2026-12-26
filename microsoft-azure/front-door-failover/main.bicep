var suffix = uniqueString(resourceGroup().id)

// the first region is the main one
var regions = [
  { name: 'West Europe', location: 'westeurope' }
  { name: 'North Europe', location: 'northeurope' }
]

// both come from registry.bicep
resource registry 'Microsoft.ContainerRegistry/registries@2025-04-01' existing = {
  name: 'acr${suffix}'
}

resource reader 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' existing = {
  name: 'id-${suffix}'
}

resource environments 'Microsoft.App/managedEnvironments@2025-01-01' = [
  for region in regions: {
    name: 'cae-${region.location}'
    location: region.location
    properties: {}
  }
]

resource apps 'Microsoft.App/containerApps@2025-01-01' = [
  for (region, i) in regions: {
    name: 'ca-${region.location}'
    location: region.location
    identity: {
      type: 'UserAssigned'
      userAssignedIdentities: {
        '${reader.id}': {}
      }
    }
    properties: {
      environmentId: environments[i].id
      configuration: {
        ingress: {
          external: true
          targetPort: 8080
        }
        registries: [
          {
            server: registry.properties.loginServer
            identity: reader.id
          }
        ]
      }
      template: {
        containers: [
          {
            name: 'regions-api'
            image: '${registry.properties.loginServer}/regions-api:1'
            env: [
              {
                name: 'REGION'
                value: region.name
              }
            ]
            resources: {
              cpu: json('0.25')
              memory: '0.5Gi'
            }
          }
        ]
        scale: {
          minReplicas: 1
          maxReplicas: 1
        }
      }
    }
  }
]

resource frontDoor 'Microsoft.Cdn/profiles@2025-06-01' = {
  name: 'afd-${suffix}'
  location: 'global'
  sku: {
    name: 'Standard_AzureFrontDoor'
  }

  resource group 'originGroups' = {
    name: 'regions'
    properties: {
      healthProbeSettings: {
        probeProtocol: 'Https' // over HTTP the apps answer with a redirect, which counts as a failure
        probePath: '/health'
        probeRequestType: 'GET'
        probeIntervalInSeconds: 10
      }
      loadBalancingSettings: {
        sampleSize: 4
        successfulSamplesRequired: 3
      }
    }

    resource origins 'origins' = [
      for (region, i) in regions: {
        name: region.location
        properties: {
          hostName: apps[i].properties.configuration.ingress.fqdn
          originHostHeader: apps[i].properties.configuration.ingress.fqdn // the app answers only to its own name
          priority: i + 1
          weight: 1000
        }
      }
    ]
  }

  resource endpoint 'afdEndpoints' = {
    name: 'regions-${suffix}'
    location: 'global'

    resource route 'routes' = {
      name: 'default'
      properties: {
        originGroup: {
          id: group.id
        }
        patternsToMatch: ['/*']
        supportedProtocols: ['Http', 'Https']
        httpsRedirect: 'Enabled'
        forwardingProtocol: 'HttpsOnly'
        linkToDefaultDomain: 'Enabled'
      }
      dependsOn: [
        group::origins // a route needs at least one origin
      ]
    }
  }
}

output address string = 'https://${frontDoor::endpoint.properties.hostName}/'
output mainApp string = '${environment().resourceManager}${substring(apps[0].id, 1)}'
