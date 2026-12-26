@minLength(1)
param trainedModel string

resource foundry 'Microsoft.CognitiveServices/accounts@2025-06-01' existing = {
  name: 'foundry-${uniqueString(resourceGroup().id)}'
}

resource model 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = {
  parent: foundry
  name: 'classify-requests'
  sku: {
    name: 'GlobalStandard'
    capacity: 10 // thousands of tokens per minute
  }
  properties: {
    model: {
      format: 'Alibaba' // the publisher of Qwen
      name: trainedModel
      version: '1'
    }
  }
}
