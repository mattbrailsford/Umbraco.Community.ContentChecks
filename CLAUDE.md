# CLAUDE.md

Content Checks: executable, triggerable checks that tell editors (and AI agents) whether
Umbraco content is good, with a status plus actionable feedback. "Like Umbraco's Health
Checks, but for content." Design and roadmap: `docs/overview.md`.

## Stack

- Umbraco CMS: v18 on this branch (`Umbraco.Cms.*` pinned to `[18.3.1,18.999.999)` in
  `Directory.Packages.props`). v17 is maintained separately on `v17/dev`. .NET 10.
- Database: SQL Server + SQLite (EF Core, `Persistence.SqlServer` and `Persistence.Sqlite` projects).
- Frontend: Lit + UUI, in `src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client`
  (npm workspace from the repo root, built with Vite).

## Docs

Where this package's user docs live. `major-upgrade` reads this to find the pages an upgrade
makes wrong.

- Where: none yet. (`docs/` holds design specs, not user docs.)
- Versions: TODO
- Submitting: TODO

## Build & test

```bash
dotnet build Umbraco.Community.ContentChecks.slnx
dotnet test Umbraco.Community.ContentChecks.slnx   # NUnit, all three test projects:
#   Unit (Moq)
#   Integration (Umbraco.Cms.Tests.Integration, SQLite, in-memory result store)
#   PersistenceIntegration (the package's EF Core result repository against real SQLite)
npm run build          # frontend, from the repo root

# Lint/format check (C#). Fails on warnings too. Test projects don't require XML docs
# (SA1600/SA1611/SA1615 off in their csproj); EF migrations are marked generated in .editorconfig.
dotnet format Umbraco.Community.ContentChecks.slnx --verify-no-changes
dotnet format Umbraco.Community.ContentChecks.slnx   # fix

# Lint/format check (frontend, from the repo root). ESLint + Prettier; Prettier keeps this
# repo's own style (4 spaces, double quotes), not the CMS backoffice's tabs/single quotes.
npm run lint           # fix: npm run lint:fix
npm run format         # fix: npm run format:fix

# Frontend component tests (Web Test Runner, Chromium), from the repo root. Picks up
# src/**/*.test.ts; errors with "Could not find any test files" until the first one exists.
npm test

# E2E tests (Playwright + @umbraco-cms/acceptance-test-helpers), against this worktree's
# demo site. Own package.json; run `npm install` there first. Starts the demo site if it
# isn't running (the site must have run once so `git wdp-port` has a port, or set URL).
# Needs .env (copy .env.example): UMBRACO_USER_LOGIN, UMBRACO_USER_PASSWORD; optional URL.
cd tests/Umbraco.Test.ContentChecks.E2E && npx playwright test
```

Demo site: `scripts/install-demo-site.sh` generates `demos/v18/...DemoSite` (gitignored);
build it with `Umbraco.Community.ContentChecks.local.slnx`. Start it with `dotnet run` from
the demo site folder. Its port comes from `Umbraco.Community.WorktreeDevPort`, one per
worktree (main checkout: `44355`): `git wdp-port` prints it once the site has run.
`npm run generate-client` finds the site the same way, so start the site first.

The `builder` runs the lint/format check before reporting a task done.

## Feature workflow

This project uses the Umbraco Devkit. Feature plan folders live at:
`docs/plans/<feature-slug>/`
Closed plans are archived under: `docs/archive/`
Ideas for later live in: `docs/ideas/`

Pipeline: `/feature-explore` → `/feature-design` → `/feature-plan` → `/feature-build`, then
`/feature-close` once the feature's PR is merged or the plan is dropped. Each phase owns its
own file in the feature's plan folder (`BRIEF.md`, `ARCHITECTURE.md` + `SPEC.md`,
`STORIES.md` + `PLAN.md`, `BUILD-LOG.md`) — see the devkit's README for the file-ownership
table.

**Ideas:** a note about something worth doing later, not yet being planned. Any shape, any
length, no template or status: an idea only turns formal when `/feature-explore` starts from
it. Always commit an idea once written (asking first, as for any commit), so the team can see
it. `/feature-close` archives an idea once every part of it has been built or dropped.
An idea's file name (without `.md`) is its name. Refer to it by that name alone, never by path,
so moving it to the archive breaks nothing; to find it, look in the ideas folder, then the
archive. A new idea's name must not already be used there.

**Plans and the archive:** the plans folder holds only live work. The archive is history: it
records what was planned at the time, not how the code works now. Read it only to answer why
something was done, never as current design. A decision that outlives its feature goes in
`.claude/memory/` or a nested `CLAUDE.md`. Two link rules keep this safe:
- **Code never links to repo files or memory.** A comment that needs a "why" says it in a line
  or two. A longer reason goes in the nearest `CLAUDE.md`, which Claude reads anyway.
- **Docs that last never link into the plans or archive folders.** Any `CLAUDE.md`,
  `.claude/memory/`, and reference docs link to each other instead.

A plan's folder name is its name (and its branch name). One plan or idea refers to another by
name alone, never by path, so archiving either breaks nothing; to find a plan, look in the
plans folder, then the archive.

**Branch/worktree per feature:** new features start from `v18/dev` (branch-per-major: `v17/dev`
is a separate line, no forward-merge between them). Plan-folder files stay uncommitted through
`feature-explore`/`feature-design`/`feature-plan`. `feature-build` commits the plan folder to
trunk and cuts the feature's branch/worktree — named after the plan folder — the moment
building actually starts, not before (see `git-workflow`'s "Branch/worktree per feature"
section). No `WorktreeCreate` hook is configured, so `feature-build` falls back to a plain
`git checkout -b <feature-slug>` off trunk. Worktrees go in `.claude/worktrees/<name>` (already
gitignored). A session that starts in a worktree already made for the work (its branch named
for the feature) builds there and cuts nothing.

**Finding the current feature's plan folder:** once a branch/worktree exists for a feature,
its name already carries the feature slug — strip a leading `vN/` and/or type prefix such as `feat/`,
`feature/`, or `topic/` (see `git-workflow`'s branch-naming rules) and check whether the plan-folder path above has a
matching `<remainder>/` folder. If it does, that's the current feature — no need to ask which
one. Only fall back to asking when nothing matches (still on trunk, or the branch/worktree name
doesn't correspond to any plan folder).

## Conventions

TODO — filled in as feature-explore/feature-design surface real decisions worth recording
here permanently, e.g. folder structure rules, naming conventions specific to this project.

## Project memory

Two places a decision lives, by scope:
- **Scoped to one directory/module** → a nested `CLAUDE.md` in that directory. Claude reads
  the nearest one walking up from whatever it's editing (`reviewer` does this on every task).
- **Project-wide, but not worth permanently bloating this file** → `.claude/memory/` — one
  file per entry, indexed in `.claude/memory/MEMORY.md`. See `.claude/memory/README.md` for
  the format.
