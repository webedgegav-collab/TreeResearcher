using 'main.bicep'

param environmentName = 'prod'
param location = 'eastus'
param sqlAdminLogin = 'sqladmin'

// Secrets - supply via environment variables or Azure CLI --parameters flag
// az deployment group create ... --parameters sqlAdminPassword=$SQL_PASS
param sqlAdminPassword = ''
param familySearchClientId = ''
param familySearchClientSecret = ''
param naraApiKey = ''
