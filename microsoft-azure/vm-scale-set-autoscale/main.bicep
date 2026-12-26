param location string = resourceGroup().location

@secure()
param adminPassword string = newGuid() // random and never shown: nobody signs in, the SSH port is closed

var suffix = uniqueString(resourceGroup().id)
var balancerName = 'lb-${suffix}'

resource firewall 'Microsoft.Network/networkSecurityGroups@2024-07-01' = {
  name: 'nsg-${suffix}'
  location: location
  properties: {
    securityRules: [
      {
        name: 'http'
        properties: {
          priority: 100
          direction: 'Inbound'
          access: 'Allow'
          protocol: 'Tcp'
          sourceAddressPrefix: 'Internet'
          sourcePortRange: '*'
          destinationAddressPrefix: '*'
          destinationPortRange: '80'
        }
      }
    ]
  }
}

resource network 'Microsoft.Network/virtualNetworks@2024-07-01' = {
  name: 'vnet-${suffix}'
  location: location
  properties: {
    addressSpace: {
      addressPrefixes: ['10.0.0.0/16']
    }
    subnets: [
      {
        name: 'default'
        properties: {
          addressPrefix: '10.0.0.0/24'
          networkSecurityGroup: {
            id: firewall.id
          }
        }
      }
    ]
  }
}

resource publicIp 'Microsoft.Network/publicIPAddresses@2024-07-01' = {
  name: 'pip-${suffix}'
  location: location
  sku: {
    name: 'Standard'
  }
  properties: {
    publicIPAllocationMethod: 'Static'
    dnsSettings: {
      domainNameLabel: 'vmss-${suffix}'
    }
  }
}

resource balancer 'Microsoft.Network/loadBalancers@2024-07-01' = {
  name: balancerName
  location: location
  sku: {
    name: 'Standard'
  }
  properties: {
    frontendIPConfigurations: [
      {
        name: 'public'
        properties: {
          publicIPAddress: {
            id: publicIp.id
          }
        }
      }
    ]
    backendAddressPools: [
      {
        name: 'instances'
      }
    ]
    probes: [
      {
        name: 'port-80'
        properties: {
          protocol: 'Tcp'
          port: 80
          intervalInSeconds: 5
        }
      }
    ]
    loadBalancingRules: [
      {
        name: 'http'
        properties: {
          protocol: 'Tcp'
          frontendPort: 80
          backendPort: 80
          frontendIPConfiguration: {
            id: resourceId('Microsoft.Network/loadBalancers/frontendIPConfigurations', balancerName, 'public')
          }
          backendAddressPool: {
            id: resourceId('Microsoft.Network/loadBalancers/backendAddressPools', balancerName, 'instances')
          }
          probe: {
            id: resourceId('Microsoft.Network/loadBalancers/probes', balancerName, 'port-80')
          }
        }
      }
    ]
  }
}

resource scaleSet 'Microsoft.Compute/virtualMachineScaleSets@2025-04-01' = {
  name: 'vmss-${suffix}'
  location: location
  sku: {
    name: 'Standard_D2s_v6'
    capacity: 1
  }
  properties: {
    orchestrationMode: 'Flexible'
    platformFaultDomainCount: 1
    virtualMachineProfile: {
      storageProfile: {
        imageReference: {
          publisher: 'Canonical'
          offer: 'ubuntu-24_04-lts'
          sku: 'server'
          version: 'latest'
        }
        osDisk: {
          createOption: 'FromImage'
          managedDisk: {
            storageAccountType: 'StandardSSD_LRS'
          }
        }
      }
      osProfile: {
        computerNamePrefix: 'vm-'
        adminUsername: 'admin-${suffix}'
        adminPassword: adminPassword
        customData: loadFileAsBase64('cloud-init.yaml')
      }
      networkProfile: {
        networkApiVersion: '2022-11-01'
        networkInterfaceConfigurations: [
          {
            name: 'nic'
            properties: {
              primary: true
              ipConfigurations: [
                {
                  name: 'ip'
                  properties: {
                    subnet: {
                      id: network.properties.subnets[0].id
                    }
                    loadBalancerBackendAddressPools: [
                      {
                        id: balancer.properties.backendAddressPools[0].id
                      }
                    ]
                  }
                }
              ]
            }
          }
        ]
      }
    }
  }
}

var rules = [
  { operator: 'GreaterThan', threshold: 70, direction: 'Increase' }
  { operator: 'LessThan', threshold: 20, direction: 'Decrease' }
]

resource autoscale 'Microsoft.Insights/autoscaleSettings@2022-10-01' = {
  name: 'autoscale-${suffix}'
  location: location
  properties: {
    enabled: true
    targetResourceUri: scaleSet.id
    profiles: [
      {
        name: 'cpu'
        capacity: {
          minimum: '1'
          maximum: '3'
          default: '1'
        }
        rules: [
          for rule in rules: {
            metricTrigger: {
              metricName: 'Percentage CPU'
              metricResourceUri: scaleSet.id
              timeGrain: 'PT1M'
              statistic: 'Average'
              timeWindow: 'PT5M' // the average of the last 5 minutes
              timeAggregation: 'Average'
              operator: rule.operator
              threshold: rule.threshold
            }
            scaleAction: {
              direction: rule.direction
              type: 'ChangeCount'
              value: '1'
              cooldown: 'PT5M' // then no other change for 5 minutes
            }
          }
        ]
      }
    ]
  }
}

output address string = 'http://${publicIp.properties.dnsSettings.fqdn}/'
