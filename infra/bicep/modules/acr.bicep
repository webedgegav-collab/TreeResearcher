param prefix string
param location string
param uniqueSuffix string

resource acr 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: '${replace(prefix, '-', '')}acr${uniqueSuffix}'
  location: location
  sku: { name: 'Standard' }
  properties: {
    adminUserEnabled: true
    publicNetworkAccess: 'Enabled'
  }
}

output loginServer string = acr.properties.loginServer
output acrName string = acr.name
