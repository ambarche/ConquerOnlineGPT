$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'ChatControlsResumeServer\Adopt-HostFamilySchema.ps1')
& (Join-Path $PSScriptRoot 'Start-JumpAuthority5517.ps1')
