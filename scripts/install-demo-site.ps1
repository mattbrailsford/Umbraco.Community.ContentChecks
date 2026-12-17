#!/usr/bin/env pwsh
# Demo Site Setup Script (PowerShell)
# Generates a disposable Umbraco demo site (in the gitignored demos/ folder) that
# project-references the local Content Checks projects (Core, Web, StaticAssets, Persistence,
# Persistence.Sqlite and AI), with Umbraco.AI set up so the AI rubric check and the Copilot
# agent tools work. Mirrors the Umbraco.AI demo-site approach.

param(
    [switch]$SkipTemplateInstall,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot  = Split-Path -Parent $ScriptDir
Set-Location $RepoRoot

Write-Host "========================================="
Write-Host "Umbraco.Community.ContentChecks Demo Site Setup"
Write-Host "========================================="

$packagesProps = Join-Path $RepoRoot 'Directory.Packages.props'
$match = Select-String -Path $packagesProps -Pattern 'Include="Umbraco\.Cms" Version="\[([^,]+),' | Select-Object -First 1
if (-not $match) { Write-Error "Could not find Umbraco.Cms version range in $packagesProps"; exit 1 }
$templateVersion = $match.Matches[0].Groups[1].Value
$versionMajor = $templateVersion.Split('.')[0]
Write-Host "Target Umbraco.Cms template version: $templateVersion (v$versionMajor)"

$demoDir     = "demos/v$versionMajor"
$demoSiteDir = "$demoDir/Umbraco.Community.ContentChecks.DemoSite"
$localSln    = "Umbraco.Community.ContentChecks.local.slnx"

if ((Test-Path $demoDir) -and -not $Force) {
    Write-Host "Demo folder '$demoDir' already exists. Use -Force to recreate."
    exit 0
}
if ($Force) {
    if (Test-Path $demoDir) { Remove-Item -Recurse -Force $demoDir }
    if (Test-Path $localSln) { Remove-Item -Force $localSln }
}

$cleanVersion = switch ($versionMajor) { '17' { '7.*' } '18' { '8.*' } default { '' } }

if (-not $SkipTemplateInstall) {
    Write-Host "Installing Umbraco.Templates ($templateVersion)..."
    dotnet new uninstall Umbraco.Templates 2>$null | Out-Null
    dotnet new install "Umbraco.Templates::$templateVersion" --force
}

Write-Host "Creating demo folder '$demoDir'..."
New-Item -ItemType Directory -Force -Path $demoDir | Out-Null
Copy-Item "$ScriptDir/templates/Directory.Build.props" "$demoDir/Directory.Build.props"
Copy-Item "$ScriptDir/templates/Directory.Packages.props" "$demoDir/Directory.Packages.props"

Write-Host "Creating Umbraco demo site..."
Push-Location $demoDir
dotnet new umbraco --force -n "Umbraco.Community.ContentChecks.DemoSite" `
    --friendly-name "Administrator" --email "admin@example.com" --password "password1234" `
    --development-database-type SQLite
Pop-Location

# Per-worktree dev port. Umbraco.Community.WorktreeDevPort gives each git worktree its own
# stable port (main checkout: 44355), so demo sites in several worktrees can run at once.
# `git wdp-port` prints the current worktree's port.
New-Item -ItemType Directory -Force -Path "$demoSiteDir/Properties" | Out-Null
Copy-Item "$ScriptDir/templates/launchSettings.json" "$demoSiteDir/Properties/launchSettings.json"
dotnet add "$demoSiteDir/Umbraco.Community.ContentChecks.DemoSite.csproj" package Umbraco.Community.WorktreeDevPort

# Application URL on that same port. Without an explicit one, Umbraco's URL auto-detection
# leaves it unset outside of a real request, and markup checks (which fetch the rendered page
# over HTTP) fail with "Connection refused (localhost:80)".
Copy-Item "$ScriptDir/templates/WorktreeApplicationUrlComposer.cs" "$demoSiteDir/WorktreeApplicationUrlComposer.cs"

Push-Location $demoSiteDir
if ($cleanVersion) {
    Write-Host "Installing Clean starter kit ($cleanVersion)..."
    dotnet add package Clean --version $cleanVersion
} else {
    Write-Host "Warning: no Clean version mapping for v$versionMajor; installing latest stable."
    dotnet add package Clean
}
Pop-Location

# Fixed UserSecretsId, shared with the Umbraco.AI demo site, so the AI API keys already saved
# there are reused and survive demo recreations. Keys never go in this repo.
$userSecretsId = 'd4e8f2a1-6b3c-4e5f-9a8b-7c2d1e4f3a6b'
$csprojPath = "$demoSiteDir/Umbraco.Community.ContentChecks.DemoSite.csproj"
Write-Host "Setting UserSecretsId ($userSecretsId)..."
$csproj = Get-Content $csprojPath -Raw
$csproj = ([regex]'</PropertyGroup>').Replace($csproj, "    <UserSecretsId>$userSecretsId</UserSecretsId>`n  </PropertyGroup>", 1)
Set-Content -Path $csprojPath -Value $csproj -NoNewline

# EF Core at the version the Persistence projects build against. Without a direct reference the
# demo restores a lower version and fails at runtime (not build time) loading Persistence.Sqlite's
# EF Core dependency.
$efMatch = Select-String -Path $packagesProps -Pattern 'Include="Microsoft\.EntityFrameworkCore\.Design" Version="([^"]+)"' | Select-Object -First 1
$efVersion = $efMatch.Matches[0].Groups[1].Value
Write-Host "Adding EF Core ($efVersion)..."
dotnet add $csprojPath package Microsoft.EntityFrameworkCore --version $efVersion
dotnet add $csprojPath package Microsoft.EntityFrameworkCore.Relational --version $efVersion

# Umbraco.AI. TypeSafe is the decision provider the AI rubric check needs; Anthropic and the
# Copilot workspace are for trying the Content Checks agent tools.
Write-Host "Adding Umbraco.AI packages..."
foreach ($pkg in 'Umbraco.AI', 'Umbraco.AI.TypeSafe', 'Umbraco.AI.Anthropic', 'Umbraco.AI.Agent.Copilot.Workspace') {
    dotnet add $csprojPath package $pkg --version "$versionMajor.*"
}

# Seed the AI connections, profiles and agent on first startup (keys from user secrets).
Copy-Item "$ScriptDir/templates/ContentChecksAISeedData.cs" "$demoSiteDir/ContentChecksAISeedData.cs"

# Turn on Umbraco.AI's experimental Decision capability, which the AI rubric check uses.
# Without it, decision profiles can't be created.
$devSettingsPath = "$demoSiteDir/appsettings.Development.json"
$devSettings = Get-Content $devSettingsPath -Raw | ConvertFrom-Json -AsHashtable
if (-not $devSettings.ContainsKey('Umbraco')) { $devSettings['Umbraco'] = @{} }
if (-not $devSettings['Umbraco'].ContainsKey('AI')) { $devSettings['Umbraco']['AI'] = @{} }
if (-not $devSettings['Umbraco']['AI'].ContainsKey('Experimental')) { $devSettings['Umbraco']['AI']['Experimental'] = @{} }
$devSettings['Umbraco']['AI']['Experimental']['Decision'] = $true
$devSettings | ConvertTo-Json -Depth 20 | Set-Content -Path $devSettingsPath

# Give the Administrators group the Content Checks section on first startup.
Copy-Item "$ScriptDir/templates/ContentChecksAdminSectionSeed.cs" "$demoSiteDir/ContentChecksAdminSectionSeed.cs"

# Seed a content check policy on the Home document type on first startup.
Copy-Item "$ScriptDir/templates/ContentChecksPolicySeed.cs" "$demoSiteDir/ContentChecksPolicySeed.cs"

# Fill the Home page with realistic blocks (testimonials, nested FAQs) and block checks.
Copy-Item "$ScriptDir/templates/ContentChecksBlocksSeed.cs" "$demoSiteDir/ContentChecksBlocksSeed.cs"
# The seed adds testimonial and FAQ blocks, and the front end needs a partial view for each.
New-Item -ItemType Directory -Force -Path "$demoSiteDir/Views/Partials/blocklist/Components" | Out-Null
Copy-Item "$ScriptDir/templates/Views/blocklist/Components/*.cshtml" "$demoSiteDir/Views/Partials/blocklist/Components/"

# Wrap the Clean layout's page body in <main>. The layout has none, so markup checks could only
# attribute findings by matching fields, not by the content area.
$masterPath = "$demoSiteDir/Views/master.cshtml"
$master = Get-Content -Raw -Path $masterPath
if ($master -notmatch '<main') {
    if ([regex]::Matches($master, [regex]::Escape('@RenderBody()')).Count -ne 1) { throw "Expected one @RenderBody() in $masterPath" }
    $master = $master.Replace('@RenderBody()', "<main>`n        @RenderBody()`n    </main>")
    [System.IO.File]::WriteAllText((Resolve-Path $masterPath), $master, (New-Object System.Text.UTF8Encoding($true)))
}

# A second Home page whose content passes every Mandatory check, so the AI rubric check runs on it.
Copy-Item "$ScriptDir/templates/ContentChecksPricingPageSeed.cs" "$demoSiteDir/ContentChecksPricingPageSeed.cs"

$ccProjects = @(
    "src/Umbraco.Community.ContentChecks.Core/Umbraco.Community.ContentChecks.Core.csproj",
    "src/Umbraco.Community.ContentChecks.Web/Umbraco.Community.ContentChecks.Web.csproj",
    "src/Umbraco.Community.ContentChecks.Web.StaticAssets/Umbraco.Community.ContentChecks.Web.StaticAssets.csproj",
    "src/Umbraco.Community.ContentChecks.Persistence/Umbraco.Community.ContentChecks.Persistence.csproj",
    "src/Umbraco.Community.ContentChecks.Persistence.Sqlite/Umbraco.Community.ContentChecks.Persistence.Sqlite.csproj",
    "src/Umbraco.Community.ContentChecks.AI/Umbraco.Community.ContentChecks.AI.csproj"
)
Write-Host "Adding project references to the Content Checks projects..."
dotnet add $csprojPath reference @ccProjects

Write-Host "Creating local solution '$localSln'..."
dotnet new sln -n "Umbraco.Community.ContentChecks.local" --format slnx --force | Out-Null
dotnet sln $localSln add @ccProjects `
    "src/Umbraco.Community.ContentChecks.Persistence.SqlServer/Umbraco.Community.ContentChecks.Persistence.SqlServer.csproj" `
    "tests/Umbraco.Test.ContentChecks.Unit/Umbraco.Test.ContentChecks.Unit.csproj" `
    "tests/Umbraco.Test.ContentChecks.Integration/Umbraco.Test.ContentChecks.Integration.csproj" `
    $csprojPath | Out-Null

# Warn (without printing any values) if the AI keys aren't in the shared secrets store yet.
$secretsList = (dotnet user-secrets list --id $userSecretsId 2>$null) -join "`n"
$missingKeys = @('Umbraco:AI:Secrets:AnthropicApiKey', 'Umbraco:AI:Secrets:TypeSafeApiKey') |
    Where-Object { $secretsList -notmatch "(?m)^$([regex]::Escape($_)) = " }

Write-Host ""
Write-Host "Setup Complete! Solution: $localSln  |  Demo site: $demoSiteDir  |  admin@example.com / password1234"
if ($missingKeys) {
    Write-Host ""
    Write-Host "AI keys not found in user secrets. The AI features need them:"
    foreach ($key in $missingKeys) {
        Write-Host "  dotnet user-secrets set `"$key`" `"<key>`" --id $userSecretsId"
    }
}
