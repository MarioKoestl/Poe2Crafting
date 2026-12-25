<#
.SYNOPSIS
    Runs the POE2 Crafting Simulator as a Windows service that starts with Windows.

.DESCRIPTION
    install    Publish the current code, install (or update) the service and start it. Run it again after code changes.
    restart    Restart the service, e.g. after data/ changed (the data is read once at start).
    uninstall  Stop and remove the service and its program folder. Projects, guides and caches stay in the repository.
    status     Show whether the service is installed, running and answering.

    The service runs from "C:\Program Files\POE2Crafting" under its own virtual account (NT SERVICE\POE2Crafting, no password,
    only the folder rights granted here). It reads data/ of this repository and saves projects, guides and caches next to it,
    the same folders `dotnet run` uses. It listens on its own port (default 5080), so `dotnet run` (5000) keeps working beside it.
    install, restart and uninstall need administrator rights: started without them, the script asks via UAC.

.EXAMPLE
    .\tools\service.ps1 install
.EXAMPLE
    .\tools\service.ps1 install -Port 5001
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('install', 'restart', 'uninstall', 'status')]
    [string]$Action = 'status',
    [int]$Port = 5080,
    # internal: set when the script runs itself elevated, its output goes here for the calling window
    [string]$Log
)

$ErrorActionPreference = 'Stop'
$ServiceName = 'POE2Crafting'
$DisplayName = 'POE2 Crafting Simulator'
$Account = "NT SERVICE\$ServiceName"
# the app's name: ASP.NET Core writes warnings and errors of the service to the Application event log under it
$EventSource = 'POE2Crafting.Web'
$Root = Split-Path -Parent $PSScriptRoot
$DataFolder = Join-Path $Root 'data'
# what the app writes next to data/ (defaults in Program.cs)
$WritableFolders = 'projects', 'saved-guides', 'market-cache', 'ninja-cache' | ForEach-Object { Join-Path $Root $_ }
$Staging = Join-Path $Root 'artifacts\service'
$InstallFolder = Join-Path $env:ProgramFiles $ServiceName
$Exe = Join-Path $InstallFolder 'POE2Crafting.Web.exe'

function Say([string]$Text) {
    Write-Host $Text
    if ($Log) { Add-Content -LiteralPath $Log -Value $Text -Encoding UTF8 }
}

function Test-Admin {
    $principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# Runs a console program and throws with its output when the exit code says it failed.
function Invoke-Native([string]$Program, [string[]]$Arguments, [int]$MaxSuccessCode = 0) {
    # Windows PowerShell turns stderr lines into errors, which 'Stop' would throw on the first warning
    $ErrorActionPreference = 'Continue'
    $output = & $Program @Arguments 2>&1 | Out-String
    if ($LASTEXITCODE -gt $MaxSuccessCode) { throw "$Program $($Arguments -join ' ') failed (exit code $LASTEXITCODE):`n$output" }
}

function Get-ServiceInfo { Get-CimInstance Win32_Service -Filter "Name='$ServiceName'" }

# The URL the installed service listens on (from its command line), otherwise the one it would get.
function Get-ServiceUrl {
    $service = Get-ServiceInfo
    if ($service -and $service.PathName -match '--urls (\S+)') { $Matches[1] } else { "http://localhost:$Port" }
}

function Test-Url([string]$Url) {
    try { (Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200 } catch { $false }
}

function Stop-AppService {
    $service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if (-not $service -or $service.Status -eq 'Stopped') { return }
    Say 'Stopping the service ...'
    Stop-Service -Name $ServiceName -Force
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
}

function Grant-Access([string]$Path, [string]$Rights) {
    Invoke-Native icacls.exe @($Path, '/grant', "${Account}:(OI)(CI)$Rights", '/Q')
}

function Assert-PortFree {
    $service = Get-ServiceInfo
    $owners = Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($owner in $owners) {
        if ($service -and $owner -eq $service.ProcessId) { continue }
        $name = (Get-Process -Id $owner -ErrorAction SilentlyContinue).ProcessName
        throw "Port $Port is already used by $name (process $owner). Pick another one: .\tools\service.ps1 install -Port <port>"
    }
}

function Publish-App {
    Say "Publishing the current code to $Staging ..."
    if (Test-Path $Staging) { Remove-Item -LiteralPath $Staging -Recurse -Force }
    Invoke-Native dotnet @('publish', (Join-Path $Root 'src\POE2Crafting.Web'), '-c', 'Release', '-o', $Staging, '--nologo')
}

function Install-AppService {
    if (-not (Test-Path (Join-Path $Staging 'POE2Crafting.Web.exe'))) { throw "Nothing published in $Staging." }
    Stop-AppService
    Say "Copying the program to $InstallFolder ..."
    # /MIR also deletes files the new version no longer has; the retries cover a process that is still exiting
    Invoke-Native robocopy.exe @($Staging, $InstallFolder, '/MIR', '/R:10', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP') -MaxSuccessCode 7

    $url = "http://localhost:$Port"
    $command = "`"$Exe`" --DataFolder `"$DataFolder`" --urls $url"
    $service = Get-ServiceInfo
    if (-not $service) {
        Say "Creating the service $ServiceName ..."
        New-Service -Name $ServiceName -BinaryPathName $command -DisplayName $DisplayName -StartupType Automatic `
            -Description "Path of Exile 2 crafting simulator on $url" | Out-Null
    }
    elseif ($service.PathName -ne $command) {
        $result = Invoke-CimMethod -InputObject $service -MethodName Change -Arguments @{ PathName = $command }
        if ($result.ReturnValue -ne 0) { throw "Could not update the service command (error $($result.ReturnValue))." }
        Invoke-Native sc.exe @('description', $ServiceName, "Path of Exile 2 crafting simulator on $url")
    }
    # its own virtual account instead of LocalSystem: no password, only the rights granted below
    Invoke-Native sc.exe @('config', $ServiceName, 'obj=', $Account, 'start=', 'auto')
    # a crash restarts it: twice after 10 s, then after a minute; the count resets after a day
    Invoke-Native sc.exe @('failure', $ServiceName, 'reset=', '86400', 'actions=', 'restart/10000/restart/10000/restart/60000')

    Say "Granting $Account access to the program, data/ and the folders the app writes ..."
    Grant-Access $InstallFolder 'RX'
    Grant-Access $DataFolder 'RX'
    foreach ($folder in $WritableFolders) {
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        Grant-Access $folder 'M'
    }
    if (-not [Diagnostics.EventLog]::SourceExists($EventSource)) { New-EventLog -LogName Application -Source $EventSource }

    Say 'Starting the service ...'
    Start-Service -Name $ServiceName
}

function Restart-AppService {
    if (-not (Get-ServiceInfo)) { throw "$DisplayName is not installed. Install it with: .\tools\service.ps1 install" }
    Stop-AppService
    Say 'Starting the service ...'
    Start-Service -Name $ServiceName
}

function Uninstall-AppService {
    if (Get-ServiceInfo) {
        Stop-AppService
        # the account name only resolves while the service exists
        foreach ($folder in @($DataFolder) + $WritableFolders) {
            if (Test-Path $folder) { Invoke-Native icacls.exe @($folder, '/remove', $Account, '/Q') }
        }
        Say 'Removing the service ...'
        Invoke-Native sc.exe @('delete', $ServiceName)
    }
    if (Test-Path $InstallFolder) {
        Say "Deleting $InstallFolder ..."
        for ($try = 1; ; $try++) {
            try { Remove-Item -LiteralPath $InstallFolder -Recurse -Force; break }
            catch { if ($try -ge 10) { throw }; Start-Sleep -Seconds 1 }   # the stopped process may still be exiting
        }
    }
    if ([Diagnostics.EventLog]::SourceExists($EventSource)) { Remove-EventLog -Source $EventSource }
    Say 'Uninstalled. Projects, guides and caches are still in the repository.'
}

# Runs the step directly as administrator, otherwise runs this script elevated (UAC prompt) and shows its output here.
function Invoke-AsAdmin([scriptblock]$Step) {
    if (Test-Admin) { & $Step; return }
    $logFile = Join-Path $env:TEMP "$ServiceName-service.log"
    Set-Content -LiteralPath $logFile -Value '' -Encoding UTF8
    $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" $Action -Port $Port -Log `"$logFile`""
    try { $process = Start-Process powershell.exe -Verb RunAs -ArgumentList $arguments -WindowStyle Hidden -PassThru }
    catch { throw "'$Action' needs administrator rights, the elevated start failed: $($_.Exception.Message)" }
    $null = $process.Handle   # keeps the exit code readable after the elevated process ends
    $process.WaitForExit()
    Get-Content -LiteralPath $logFile | Where-Object { $_ } | Write-Host
    if ($process.ExitCode -ne 0) { throw "'$Action' failed." }
}

function Show-RecentErrors {
    $filter = @{ LogName = 'Application'; ProviderName = $EventSource, '.NET Runtime', 'Application Error'; StartTime = (Get-Date).AddMinutes(-10) }
    try { $events = Get-WinEvent -FilterHashtable $filter -MaxEvents 3 -ErrorAction Stop } catch { return }
    foreach ($event in $events) {
        Say "--- $($event.TimeCreated) $($event.ProviderName)"
        Say (($event.Message -split "`r?`n" | Select-Object -First 12) -join "`n")
    }
}

function Wait-Ready {
    $url = Get-ServiceUrl
    Say "Waiting for $url ..."
    $deadline = (Get-Date).AddSeconds(90)
    while ((Get-Date) -lt $deadline) {
        $service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
        if (-not $service -or $service.Status -eq 'Stopped') { break }
        if (Test-Url $url) {
            Say "$DisplayName is running on $url and starts with Windows."
            return
        }
        Start-Sleep -Seconds 1
    }
    Show-RecentErrors
    throw "The service does not answer on $url (Event Viewer > Windows Logs > Application has the details)."
}

function Show-Status {
    $service = Get-ServiceInfo
    if (-not $service) {
        Say "$DisplayName is not installed as a service. Install it with: .\tools\service.ps1 install"
        return
    }
    $url = Get-ServiceUrl
    $answer = if (Test-Url $url) { 'answering' } else { 'not answering' }
    Say "Service: $($service.Name) - $($service.State), start $($service.StartMode), account $($service.StartName)"
    Say "Command: $($service.PathName)"
    Say "URL:     $url ($answer)"
}

$adminSteps = @{ install = { Install-AppService }; restart = { Restart-AppService }; uninstall = { Uninstall-AppService } }

if ($Log) {
    # the elevated copy: only the part that needs administrator rights, errors go to the caller's window
    try { & $adminSteps[$Action]; exit 0 }
    catch { Say "ERROR: $($_.Exception.Message)"; Show-RecentErrors; exit 1 }
}

switch ($Action) {
    'install' {
        Assert-PortFree
        Publish-App
        Invoke-AsAdmin $adminSteps.install
        Wait-Ready
    }
    'restart' {
        Invoke-AsAdmin $adminSteps.restart
        Wait-Ready
    }
    'uninstall' { Invoke-AsAdmin $adminSteps.uninstall }
    'status' { Show-Status }
}
