param prefix string
param location string
param acrLoginServer string
param keyVaultUri string
param appInsightsConnectionString string
param sqlServerFqdn string
param sqlDatabaseName string
param sqlAdminLogin string
param redisHostName string

@description('API image tag to deploy')
param apiImageTag string = 'latest'

@description('Web image tag to deploy')
param webImageTag string = 'latest'

// Container Apps Environment
resource caEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${prefix}-cae'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'azure-monitor'
    }
  }
}

// API Container App
resource apiApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${prefix}-api'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    environmentId: caEnvironment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        transport: 'http'       // CRITICAL: 'http' not 'http2' for WebSocket/SignalR support
        allowInsecure: false
      }
      secrets: [
        {
          name: 'appinsights-conn'
          keyVaultUrl: '${keyVaultUri}secrets/AppInsightsConnectionString'
          identity: 'system'
        }
        {
          name: 'sql-password'
          keyVaultUrl: '${keyVaultUri}secrets/SqlAdminPassword'
          identity: 'system'
        }
        {
          name: 'fs-client-id'
          keyVaultUrl: '${keyVaultUri}secrets/FamilySearchClientId'
          identity: 'system'
        }
        {
          name: 'fs-client-secret'
          keyVaultUrl: '${keyVaultUri}secrets/FamilySearchClientSecret'
          identity: 'system'
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: '${acrLoginServer}/treeresearcher-api:${apiImageTag}'
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ApplicationInsights__ConnectionString', secretRef: 'appinsights-conn' }
            {
              name: 'ConnectionStrings__DefaultConnection'
              value: 'Server=tcp:${sqlServerFqdn},1433;Initial Catalog=${sqlDatabaseName};User ID=${sqlAdminLogin};Password=$(sql-password);Encrypt=True;TrustServerCertificate=False;'
            }
            { name: 'FamilySearch__ClientId', secretRef: 'fs-client-id' }
            { name: 'FamilySearch__ClientSecret', secretRef: 'fs-client-secret' }
          ]
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 5
        rules: [
          {
            name: 'http-scaling'
            http: {
              metadata: {
                concurrentRequests: '50'
              }
            }
          }
        ]
      }
    }
  }
}

// Web/Blazor Container App
resource webApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${prefix}-web'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    environmentId: caEnvironment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        transport: 'http'        // CRITICAL: Must be 'http' for Blazor Server WebSockets (SignalR)
        allowInsecure: false
        stickySessions: {        // Session affinity required for Blazor Server multi-replica
          affinity: 'sticky'
        }
      }
      secrets: [
        {
          name: 'appinsights-conn'
          keyVaultUrl: '${keyVaultUri}secrets/AppInsightsConnectionString'
          identity: 'system'
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'web'
          image: '${acrLoginServer}/treeresearcher-web:${webImageTag}'
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ApiBaseUrl', value: 'https://${apiApp.properties.configuration.ingress.fqdn}' }
            { name: 'ApplicationInsights__ConnectionString', secretRef: 'appinsights-conn' }
          ]
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 3
        rules: [
          {
            name: 'http-scaling'
            http: {
              metadata: {
                concurrentRequests: '100'
              }
            }
          }
        ]
      }
    }
  }
}

output apiUrl string = 'https://${apiApp.properties.configuration.ingress.fqdn}'
output webUrl string = 'https://${webApp.properties.configuration.ingress.fqdn}'
output apiAppName string = apiApp.name
output webAppName string = webApp.name
output environmentName string = caEnvironment.name
