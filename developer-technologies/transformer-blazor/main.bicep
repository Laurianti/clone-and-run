param location string = resourceGroup().location

resource site 'Microsoft.Web/staticSites@2025-03-01' = {
  name: 'site-${uniqueString(resourceGroup().id)}'
  location: location
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {}
}

output name string = site.name
