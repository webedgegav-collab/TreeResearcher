// TreeResearcher Azure Infrastructure
// Deploy with: az deployment group create --resource-group <rg> --template-file main.bicep --parameters main.bicepparam

@description('Environment name (dev, staging, prod)')
param environmentName string = 'prod'

@description('Azure region for all resources')
param location string = resourceGroup().location

@description('SQL Server administrator login')
param sqlAdminLogin string = 'sqladmin'

@description('SQL Server administrator password')
@secure()
param sqlAdminPassword string

@description('FamilySearch Client ID')
@secure()
param familySearchClientId string

@description('FamilySearch Client Secret')
@secure()
param familySearchClientSecret string

@description('National Archives API Key')
@secure()
param naraApiKey string = ''

var prefix = 'tr${environmentName}'
var uniqueSuffix = uniqueString(resourceGroup().id)

// --- Application Insights + Log Analytics ---
module monitoring 'modules/appinsights.bicep' = {
  name: 'monitoring'
  params: {
    prefix: prefix
    location: location
  }
}

// --- Azure Container Registry ---
module acr 'modules/acr.bicep' = {
  name: 'acr'
  params: {
    prefix: prefix
    location: location
    uniqueSuffix: uniqueSuffix
  }
}

// --- Key Vault ---
module keyvault 'modules/keyvault.bicep' = {
  name: 'keyvault'
  params: {
    prefix: prefix
    location: location
    uniqueSuffix: uniqueSuffix
    sqlAdminPassword: sqlAdminPassword
    familySearchClientId: familySearchClientId
    familySearchClientSecret: familySearchClientSecret
    naraApiKey: naraApiKey
    appInsightsConnectionString: monitoring.outputs.connectionString
  }
}

// --- Azure SQL ---
module sql 'modules/sql.bicep' = {
  name: 'sql'
  params: {
    prefix: prefix
    location: location
    uniqueSuffix: uniqueSuffix
    adminLogin: sqlAdminLogin
    adminPassword: sqlAdminPassword
  }
}

// --- Azure Cache for Redis ---
module redis 'modules/redis.bicep' = {
  name: 'redis'
  params: {
    prefix: prefix
    location: location
    uniqueSuffix: uniqueSuffix
  }
}

// --- Container Apps ---
module containerApps 'modules/containerapp.bicep' = {
  name: 'containerApps'
  params: {
    prefix: prefix
    location: location
    acrLoginServer: acr.outputs.loginServer
    keyVaultUri: keyvault.outputs.vaultUri
    appInsightsConnectionString: monitoring.outputs.connectionString
    sqlServerFqdn: sql.outputs.serverFqdn
    sqlDatabaseName: sql.outputs.databaseName
    sqlAdminLogin: sqlAdminLogin
    redisHostName: redis.outputs.hostName
  }
}

output apiUrl string = containerApps.outputs.apiUrl
output webUrl string = containerApps.outputs.webUrl
output acrLoginServer string = acr.outputs.loginServer
output keyVaultName string = keyvault.outputs.vaultName
