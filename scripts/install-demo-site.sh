#!/bin/bash
# Demo Site Setup Script
# Generates a disposable Umbraco demo site (in the gitignored demos/ folder) that
# project-references the local Content Checks projects (Core, Web, StaticAssets, Persistence,
# Persistence.Sqlite and AI), with Umbraco.AI set up so the AI rubric check and the Copilot
# agent tools work. Mirrors the Umbraco.AI demo-site approach.

set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" &>/dev/null && pwd )"
REPO_ROOT="$( cd "$SCRIPT_DIR/.." &>/dev/null && pwd )"
cd "$REPO_ROOT" || exit 1

SKIP_TEMPLATE_INSTALL=false
FORCE=false
while [[ $# -gt 0 ]]; do
    case $1 in
        --skip-template-install|-s) SKIP_TEMPLATE_INSTALL=true; shift ;;
        --force|-f) FORCE=true; shift ;;
        --help|-h)
            echo "Usage: $0 [OPTIONS]"
            echo "  -s, --skip-template-install  Skip reinstalling Umbraco.Templates"
            echo "  -f, --force                  Recreate the demo if it already exists"
            echo "  -h, --help                   Show this help"
            exit 0 ;;
        *) echo "Unknown option: $1"; exit 1 ;;
    esac
done

echo "========================================="
echo "Umbraco.Community.ContentChecks Demo Site Setup"
echo "========================================="

# Detect target CMS major from the lower bound of the Umbraco.Cms range in Directory.Packages.props
PACKAGES_PROPS_PATH="$REPO_ROOT/Directory.Packages.props"
TEMPLATE_VERSION=$(grep -oE 'Include="Umbraco\.Cms" Version="\[[^,]+,' "$PACKAGES_PROPS_PATH" | grep -oE '\[[^,]+,' | tr -d '[,')
if [ -z "$TEMPLATE_VERSION" ]; then
    echo "ERROR: Could not find Umbraco.Cms version range in $PACKAGES_PROPS_PATH" >&2
    exit 1
fi
VERSION_MAJOR=$(echo "$TEMPLATE_VERSION" | cut -d. -f1)
echo "Target Umbraco.Cms template version: $TEMPLATE_VERSION (v$VERSION_MAJOR)"

DEMO_DIR="demos/v${VERSION_MAJOR}"
DEMO_SITE_DIR="${DEMO_DIR}/Umbraco.Community.ContentChecks.DemoSite"
LOCAL_SLN="Umbraco.Community.ContentChecks.local.slnx"

if [ -d "$DEMO_DIR" ] && [ "$FORCE" = false ]; then
    echo "Demo folder '$DEMO_DIR' already exists. Use --force to recreate."
    exit 0
fi
if [ "$FORCE" = true ]; then
    rm -rf "$DEMO_DIR"
    rm -f "$LOCAL_SLN"
fi

# Clean starter kit major does not track the CMS major — map explicitly.
case "$VERSION_MAJOR" in
    17) CLEAN_VERSION="7.*" ;;
    18) CLEAN_VERSION="8.*" ;;
    *)  CLEAN_VERSION="" ;;
esac

# Step 1: Umbraco templates
if [ "$SKIP_TEMPLATE_INSTALL" = false ]; then
    echo "Installing Umbraco.Templates ($TEMPLATE_VERSION)..."
    dotnet new uninstall Umbraco.Templates >/dev/null 2>&1 || true
    dotnet new install "Umbraco.Templates::${TEMPLATE_VERSION}" --force
fi

# Step 2: Demo folder + overrides (disable CPM / package validation for the generated site)
echo "Creating demo folder '$DEMO_DIR'..."
mkdir -p "$DEMO_DIR"
cp "$SCRIPT_DIR/templates/Directory.Build.props" "$DEMO_DIR/Directory.Build.props"
cp "$SCRIPT_DIR/templates/Directory.Packages.props" "$DEMO_DIR/Directory.Packages.props"

# Step 3: Scaffold the Umbraco site
echo "Creating Umbraco demo site..."
pushd "$DEMO_DIR" > /dev/null
dotnet new umbraco --force -n "Umbraco.Community.ContentChecks.DemoSite" \
    --friendly-name "Administrator" --email "admin@example.com" --password "password1234" \
    --development-database-type SQLite
popd > /dev/null

# Step 3.1: Per-worktree dev port. Umbraco.Community.WorktreeDevPort gives each git worktree
# its own stable port (main checkout: 44355), so demo sites in several worktrees can run at
# once. `git wdp-port` prints the current worktree's port.
mkdir -p "$DEMO_SITE_DIR/Properties"
cp "$SCRIPT_DIR/templates/launchSettings.json" "$DEMO_SITE_DIR/Properties/launchSettings.json"
dotnet add "$DEMO_SITE_DIR/Umbraco.Community.ContentChecks.DemoSite.csproj" package Umbraco.Community.WorktreeDevPort

# Step 3.1.1: Application URL on that same port. Without an explicit one, Umbraco's URL
# auto-detection leaves it unset outside of a real request, and markup checks (which fetch
# the rendered page over HTTP) fail with "Connection refused (localhost:80)".
cp "$SCRIPT_DIR/templates/WorktreeApplicationUrlComposer.cs" "$DEMO_SITE_DIR/WorktreeApplicationUrlComposer.cs"

# Step 3.2: Clean starter kit
pushd "$DEMO_SITE_DIR" > /dev/null
if [ -n "$CLEAN_VERSION" ]; then
    echo "Installing Clean starter kit ($CLEAN_VERSION)..."
    dotnet add package Clean --version "$CLEAN_VERSION"
else
    echo "Warning: no Clean version mapping for v$VERSION_MAJOR; installing latest stable."
    dotnet add package Clean
fi
popd > /dev/null

# Step 3.3: Fixed UserSecretsId, shared with the Umbraco.AI demo site, so the AI API keys
# already saved there are reused and survive demo recreations. Keys never go in this repo.
USER_SECRETS_ID="d4e8f2a1-6b3c-4e5f-9a8b-7c2d1e4f3a6b"
CSPROJ_PATH="$DEMO_SITE_DIR/Umbraco.Community.ContentChecks.DemoSite.csproj"
echo "Setting UserSecretsId ($USER_SECRETS_ID)..."
python3 - "$CSPROJ_PATH" "$USER_SECRETS_ID" <<'PY'
import sys
path, uid = sys.argv[1], sys.argv[2]
content = open(path).read()
content = content.replace('</PropertyGroup>', '    <UserSecretsId>' + uid + '</UserSecretsId>\n  </PropertyGroup>', 1)
open(path, 'w').write(content)
PY

# Step 3.4: EF Core at the version the Persistence projects build against. Without a direct
# reference the demo restores a lower version and fails at runtime (not build time) loading
# Persistence.Sqlite's EF Core dependency.
EF_VERSION=$(grep -oE 'Include="Microsoft\.EntityFrameworkCore\.Design" Version="[^"]+"' "$PACKAGES_PROPS_PATH" | grep -oE 'Version="[^"]+"' | cut -d'"' -f2)
echo "Adding EF Core ($EF_VERSION)..."
dotnet add "$CSPROJ_PATH" package Microsoft.EntityFrameworkCore --version "$EF_VERSION"
dotnet add "$CSPROJ_PATH" package Microsoft.EntityFrameworkCore.Relational --version "$EF_VERSION"

# Step 3.5: Umbraco.AI. TypeSafe is the decision provider the AI rubric check needs; Anthropic
# and the Copilot workspace are for trying the Content Checks agent tools.
echo "Adding Umbraco.AI packages..."
for pkg in Umbraco.AI Umbraco.AI.TypeSafe Umbraco.AI.Anthropic Umbraco.AI.Agent.Copilot.Workspace; do
    dotnet add "$CSPROJ_PATH" package "$pkg" --version "${VERSION_MAJOR}.*"
done

# Step 3.6: Seed the AI connections, profiles and agent on first startup (keys from user secrets).
cp "$SCRIPT_DIR/templates/ContentChecksAISeedData.cs" "$DEMO_SITE_DIR/ContentChecksAISeedData.cs"

# Step 3.7: Turn on Umbraco.AI's experimental Decision capability, which the AI rubric check
# uses. Without it, decision profiles can't be created.
python3 - "$DEMO_SITE_DIR/appsettings.Development.json" <<'PY'
import json, sys
path = sys.argv[1]
with open(path, encoding='utf-8-sig') as f:
    s = json.load(f)
s.setdefault('Umbraco', {}).setdefault('AI', {}).setdefault('Experimental', {})['Decision'] = True
with open(path, 'w', encoding='utf-8') as f:
    json.dump(s, f, indent=2)
    f.write('\n')
PY

# Step 3.7.1: Add the Suggest a fix settings. An empty Profile uses Umbraco.AI's default chat profile.
python3 - "$DEMO_SITE_DIR/appsettings.Development.json" <<'PY'
import json, sys
path = sys.argv[1]
with open(path, encoding='utf-8-sig') as f:
    s = json.load(f)
s.setdefault('ContentChecks', {}).setdefault('Suggestions', {}).setdefault('Profile', '')
with open(path, 'w', encoding='utf-8') as f:
    json.dump(s, f, indent=2)
    f.write('\n')
PY

# Step 3.8: Give the Administrators group the Content Checks section on first startup.
cp "$SCRIPT_DIR/templates/ContentChecksAdminSectionSeed.cs" "$DEMO_SITE_DIR/ContentChecksAdminSectionSeed.cs"

# Step 3.9: Seed a content check policy on the Home document type on first startup.
cp "$SCRIPT_DIR/templates/ContentChecksPolicySeed.cs" "$DEMO_SITE_DIR/ContentChecksPolicySeed.cs"

# Step 3.9.1: Fill the Home page with realistic blocks (testimonials, nested FAQs) and block checks.
cp "$SCRIPT_DIR/templates/ContentChecksBlocksSeed.cs" "$DEMO_SITE_DIR/ContentChecksBlocksSeed.cs"
# The seed adds testimonial and FAQ blocks, and the front end needs a partial view for each.
mkdir -p "$DEMO_SITE_DIR/Views/Partials/blocklist/Components"
cp "$SCRIPT_DIR"/templates/Views/blocklist/Components/*.cshtml "$DEMO_SITE_DIR/Views/Partials/blocklist/Components/"

# Step 3.9.1.1: Wrap the Clean layout's page body in <main> on startup (the layout only exists
# once Clean's package migration has run, so it can't be patched on disk here).
cp "$SCRIPT_DIR/templates/ContentChecksMainWrapSeed.cs" "$DEMO_SITE_DIR/ContentChecksMainWrapSeed.cs"

# Step 3.9.2: A second Home page with a meta description (Recommended), so its property checks pass and the AI rubric check can fail it.
cp "$SCRIPT_DIR/templates/ContentChecksPricingPageSeed.cs" "$DEMO_SITE_DIR/ContentChecksPricingPageSeed.cs"

# Step 3.9.3: A Danish language and a culture-variant FAQ page, to try a nested Apply on a variant field.
cp "$SCRIPT_DIR/templates/ContentChecksMultilingualSeed.cs" "$DEMO_SITE_DIR/ContentChecksMultilingualSeed.cs"

# Step 4: Reference the local Content Checks projects
CC_PROJECTS=(
    "src/Umbraco.Community.ContentChecks.Core/Umbraco.Community.ContentChecks.Core.csproj"
    "src/Umbraco.Community.ContentChecks.Web/Umbraco.Community.ContentChecks.Web.csproj"
    "src/Umbraco.Community.ContentChecks.Web.StaticAssets/Umbraco.Community.ContentChecks.Web.StaticAssets.csproj"
    "src/Umbraco.Community.ContentChecks.Persistence/Umbraco.Community.ContentChecks.Persistence.csproj"
    "src/Umbraco.Community.ContentChecks.Persistence.Sqlite/Umbraco.Community.ContentChecks.Persistence.Sqlite.csproj"
    "src/Umbraco.Community.ContentChecks.AI/Umbraco.Community.ContentChecks.AI.csproj"
)
echo "Adding project references to the Content Checks projects..."
dotnet add "$CSPROJ_PATH" reference "${CC_PROJECTS[@]}"

# Step 5: Local dev solution (gitignored) tying the package + demo site together
echo "Creating local solution '$LOCAL_SLN'..."
dotnet new sln -n "Umbraco.Community.ContentChecks.local" --format slnx --force > /dev/null
dotnet sln "$LOCAL_SLN" add \
    "${CC_PROJECTS[@]}" \
    "src/Umbraco.Community.ContentChecks.Persistence.SqlServer/Umbraco.Community.ContentChecks.Persistence.SqlServer.csproj" \
    "tests/Umbraco.Test.ContentChecks.Unit/Umbraco.Test.ContentChecks.Unit.csproj" \
    "tests/Umbraco.Test.ContentChecks.Integration/Umbraco.Test.ContentChecks.Integration.csproj" \
    "$CSPROJ_PATH" > /dev/null

# Warn (without printing any values) if the AI keys aren't in the shared secrets store yet.
SECRETS_LIST=$(dotnet user-secrets list --id "$USER_SECRETS_ID" 2>/dev/null || true)
MISSING_KEYS=""
for key in Umbraco:AI:Secrets:AnthropicApiKey Umbraco:AI:Secrets:TypeSafeApiKey; do
    echo "$SECRETS_LIST" | grep -q "^$key = " || MISSING_KEYS="$MISSING_KEYS $key"
done

echo ""
echo "========================================="
echo "Setup Complete!"
echo "========================================="
echo "Solution:  $LOCAL_SLN"
echo "Demo site: $DEMO_SITE_DIR"
echo "Login:     admin@example.com / password1234"
if [ -n "$MISSING_KEYS" ]; then
    echo ""
    echo "AI keys not found in user secrets. The AI features need them:"
    for key in $MISSING_KEYS; do
        echo "  dotnet user-secrets set \"$key\" \"<key>\" --id $USER_SECRETS_ID"
    done
fi
echo ""
echo "Next: open $LOCAL_SLN, build, and run Umbraco.Community.ContentChecks.DemoSite"
