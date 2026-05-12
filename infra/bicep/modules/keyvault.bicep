param prefix string
param location string
param uniqueSuffix string

@secure()
param sqlAdminPassword string

@secure()
param familySearchClientId string

@secure()
param familySearchClientSecret string

@secure()
param naraApiKey string

param appInsightsConnectionString string

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${prefix}-kv-${uniqueSuffix}'
  location: location
  properties: {
    sku: { family: 'A', name: 'standard' }
    tenantId: tenant().tenantId
    enableRbacAuthorization: true
    softDeleteRetentionInDays: 7
    enableSoftDelete: true
  }
}

resource secretSqlPassword 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'SqlAdminPassword'
  properties: { value: sqlAdminPassword }
}

resource secretFsClientId 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'FamilySearchClientId'
  properties: { value: familySearchClientId }
}

resource secretFsClientSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'FamilySearchClientSecret'
  properties: { value: familySearchClientSecret }
}

resource secretNaraApiKey 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'NaraApiKey'
  properties: { value: naraApiKey }
}

resource secretAppInsights 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'AppInsightsConnectionString'
  properties: { value: appInsightsConnectionString }
}

output vaultUri string = keyVault.properties.vaultUri
output vaultName string = keyVault.name
