$ErrorActionPreference = "Continue"

$backupDir = Join-Path $env:ProgramData "BlokatorDesktop\network-restore-backup"
New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"

Write-Host "Blokator emergency restore"
Write-Host "1/5 Backup trenutnog DNS stanja..."
try {
    Get-DnsClientServerAddress |
        ConvertTo-Json -Depth 5 |
        Set-Content -Path (Join-Path $backupDir "dns-before-admin-restore-$stamp.json") -Encoding UTF8
} catch {
    Write-Host "Backup nije uspeo: $($_.Exception.Message)"
}

Write-Host "2/5 Reset DNS na automatski za povezane adaptere..."
try {
    Get-NetIPInterface |
        Where-Object { $_.ConnectionState -eq "Connected" -and $_.InterfaceAlias -notmatch "Loopback" } |
        ForEach-Object {
            Write-Host "Reset DNS: $($_.InterfaceAlias) / index $($_.InterfaceIndex)"
            Set-DnsClientServerAddress -InterfaceIndex $_.InterfaceIndex -ResetServerAddresses
        }
} catch {
    Write-Host "Reset preko Get-NetIPInterface nije uspeo: $($_.Exception.Message)"
}

Write-Host "3/5 Rezervni reset preko netsh..."
try {
    $adapters = Get-NetAdapter | Where-Object { $_.Status -eq "Up" }
    foreach ($adapter in $adapters) {
        netsh interface ipv4 set dnsservers name="$($adapter.Name)" source=dhcp | Out-Host
        netsh interface ipv6 set dnsservers name="$($adapter.Name)" source=dhcp | Out-Host
    }
} catch {
    Write-Host "netsh fallback nije uspeo: $($_.Exception.Message)"
}

Write-Host "4/5 Brisanje Blokator browser policy kljuceva..."
try {
    Remove-Item -LiteralPath "HKLM:\SOFTWARE\Policies\Google\Chrome\URLBlocklist" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "HKLM:\SOFTWARE\Policies\Microsoft\Edge\URLBlocklist" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "HKCU:\SOFTWARE\Policies\Google\Chrome\URLBlocklist" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "HKCU:\SOFTWARE\Policies\Microsoft\Edge\URLBlocklist" -Recurse -Force -ErrorAction SilentlyContinue
    $redirectExtensionId = "jdhglncmgdjddhnfedbdpppjegfnehal"
    $forcelists = @(
        "HKLM:\SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist",
        "HKCU:\SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist",
        "HKLM:\SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist",
        "HKCU:\SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist"
    )
    foreach ($forcelist in $forcelists) {
        if (Test-Path $forcelist) {
            $props = Get-ItemProperty -LiteralPath $forcelist
            foreach ($prop in $props.PSObject.Properties) {
                if ($prop.Name -match "^\d+$" -and ($prop.Value -as [string]).StartsWith($redirectExtensionId + ";")) {
                    Remove-ItemProperty -LiteralPath $forcelist -Name $prop.Name -ErrorAction SilentlyContinue
                }
            }
        }
    }
    Remove-Item -LiteralPath "HKLM:\SOFTWARE\Policies\Google\Chrome\3rdparty\extensions\$redirectExtensionId" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "HKCU:\SOFTWARE\Policies\Google\Chrome\3rdparty\extensions\$redirectExtensionId" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "HKLM:\SOFTWARE\Policies\Microsoft\Edge\3rdparty\extensions\$redirectExtensionId" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "HKCU:\SOFTWARE\Policies\Microsoft\Edge\3rdparty\extensions\$redirectExtensionId" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist" -Name "1704" -ErrorAction SilentlyContinue
    Remove-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist" -Name "1705" -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "$env:ProgramData\BlokatorDesktop\reels.enabled" -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "$env:ProgramData\BlokatorDesktop\black-filter.enabled" -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "$env:ProgramData\BlokatorDesktop\ad-block.enabled" -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath "$env:ProgramData\BlokatorDesktop\dns-family-filter.enabled" -Force -ErrorAction SilentlyContinue
} catch {
    Write-Host "Policy cleanup nije uspeo: $($_.Exception.Message)"
}

Write-Host "5/5 Ciscenje DNS cache-a..."
try {
    Clear-DnsClientCache
    ipconfig /flushdns | Out-Host
} catch {
    Write-Host "DNS cache cleanup nije uspeo: $($_.Exception.Message)"
}

Write-Host ""
Write-Host "Gotovo. Zatvori i ponovo otvori Chrome/Firefox. Ako internet i dalje ne radi, ugasi/upaliti Wi-Fi ili restartuj racunar."
Start-Sleep -Seconds 8
