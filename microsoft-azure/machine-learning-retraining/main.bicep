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

// The workspace uses the roles of its identity while it is being created: they must exist before.
resource workspaceIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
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
    name: guid(resourceGroup().id, workspaceIdentity.id, role)
    properties: {
      principalId: workspaceIdentity.properties.principalId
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
      '${workspaceIdentity.id}': {}
    }
  }
  properties: {
    primaryUserAssignedIdentity: workspaceIdentity.id
    storageAccount: storage.id
    keyVault: vault.id
    applicationInsights: insights.id
  }
  dependsOn: [
    workspaceAccess
  ]
}

resource cluster 'Microsoft.MachineLearningServices/workspaces/computes@2025-06-01' = {
  parent: workspace
  name: 'cpu-cluster'
  location: location
  properties: {
    computeType: 'AmlCompute'
    properties: {
      vmSize: 'Standard_E2s_v3'
      scaleSettings: {
        minNodeCount: 0 // no machine until new data arrives
        maxNodeCount: 1
        nodeIdleTimeBeforeScaleDown: 'PT10M'
      }
    }
  }
}

// each call to this endpoint starts the pipeline
resource endpoint 'Microsoft.MachineLearningServices/workspaces/batchEndpoints@2025-06-01' = {
  parent: workspace
  name: 'retrain-${suffix}'
  location: location
  properties: {
    authMode: 'AADToken'
  }
}

resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: 'id-logic-${suffix}'
  location: location
}

var dataScientist = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'f6c7c914-8db3-469d-8ca1-694a8f32e121'
)

resource startPipelines 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: workspace
  name: guid(workspace.id, appIdentity.id, dataScientist)
  properties: {
    principalId: appIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: dataScientist
  }
}

var eventSubscriptionContributor = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '428e0ff0-5e57-4d9c-a221-2c70d0e0a443'
)

resource receiveEvents 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, appIdentity.id, eventSubscriptionContributor)
  properties: {
    principalId: appIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: eventSubscriptionContributor
  }
}

var blobDataContributor = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
)

resource uploadData 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, deployer().objectId, blobDataContributor)
  properties: {
    principalId: deployer().objectId // whoever runs the deployment
    roleDefinitionId: blobDataContributor
  }
}

var eventGrid = subscriptionResourceId('Microsoft.Web/locations/managedApis', location, 'azureeventgrid')

resource connection 'Microsoft.Web/connections@2016-06-01' = {
  name: 'azureeventgrid'
  location: location
  properties: {
    displayName: 'eventgrid'
    api: {
      id: eventGrid
    }
    #disable-next-line BCP037 // the property exists, the type definition misses it
    parameterValueType: 'Alternative' // sign in with a managed identity
  }
}

// the container behind the workspaceblobstore datastore
var container = 'azureml-blobstore-${workspace.properties.workspaceId}'

resource logicApp 'Microsoft.Logic/workflows@2019-05-01' = {
  name: 'logic-${suffix}'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${appIdentity.id}': {}
    }
  }
  properties: {
    definition: {
      '$schema': 'https://schema.management.azure.com/providers/Microsoft.Logic/schemas/2016-06-01/workflowdefinition.json#'
      contentVersion: '1.0.0.0'
      parameters: {
        '$connections': {
          type: 'Object'
          defaultValue: {}
        }
      }
      triggers: {
        When_a_file_arrives: {
          type: 'ApiConnectionWebhook'
          splitOn: '@triggerBody()'
          inputs: {
            host: {
              connection: {
                name: '@parameters(\'$connections\')[\'azureeventgrid\'][\'connectionId\']'
              }
            }
            path: '/subscriptions/${subscription().subscriptionId}/providers/Microsoft.Storage.StorageAccounts/resource/eventSubscriptions'
            queries: {
              'x-ms-api-version': '2017-09-15-preview'
            }
            body: {
              properties: {
                topic: storage.id
                destination: {
                  endpointType: 'webhook'
                  properties: {
                    endpointUrl: '@{listCallbackUrl()}'
                  }
                }
                filter: {
                  includedEventTypes: [
                    'Microsoft.Storage.BlobCreated'
                  ]
                  subjectBeginsWith: '/blobServices/default/containers/${container}/blobs/new-data/'
                }
              }
            }
          }
        }
      }
      actions: {
        Start_the_pipeline: {
          type: 'Http'
          inputs: {
            method: 'POST'
            uri: endpoint.properties.scoringUri
            headers: {
              'Content-Type': 'application/json'
              'azureml-model-deployment': 'retrain' // the name in deployment.yml
            }
            authentication: {
              type: 'ManagedServiceIdentity'
              identity: appIdentity.id
              audience: 'https://ml.azure.com'
            }
            body: {
              properties: {
                InputData: {
                  train_data: {
                    JobInputType: 'UriFile'
                    // the pipeline cannot read the https address of the event: it needs the one of the datastore
                    Uri: '@{replace(triggerBody()?[\'data\']?[\'url\'], \'${storage.properties.primaryEndpoints.blob}${container}/\', \'azureml://datastores/workspaceblobstore/paths/\')}'
                  }
                  test_data: {
                    JobInputType: 'UriFile'
                    Uri: 'azureml:iris-test:1'
                  }
                }
              }
            }
          }
        }
      }
    }
    parameters: {
      '$connections': {
        value: {
          azureeventgrid: {
            id: eventGrid
            connectionId: connection.id
            connectionName: connection.name
            connectionProperties: {
              authentication: {
                type: 'ManagedServiceIdentity'
                identity: appIdentity.id
              }
            }
          }
        }
      }
    }
  }
  dependsOn: [
    // the Logic App subscribes to the events as soon as it exists: its identity needs the roles before
    startPipelines
    receiveEvents
  ]
}

output workspace string = workspace.name
output endpoint string = endpoint.name
