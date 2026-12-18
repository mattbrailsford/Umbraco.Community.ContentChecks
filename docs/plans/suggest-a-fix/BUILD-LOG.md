# Build log: suggest-a-fix

Demo site: https://127.0.0.1:44300 (worktree .claude/worktrees/suggest-a-fix; start: `dotnet run` from `demos/v18/Umbraco.Community.ContentChecks.DemoSite`; log: /private/tmp/claude-501/s/755320333154/scratchpad/demo-site-wt.log)
PR: https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/pull/7

- **T1** `d4104d5` Unit 646 passed; Integration 63 passed/8 skipped (pending T2/T3/T6 fixtures); GivenATrialRun fail-first confirmed plus non-trial control; dotnet format clean; review PASS round 1 (doc-comment fix applied); smoke = DI-resolved runner integration test (no entry point calls IsTrial yet, no screen)
- **T2** `467d82f` Unit 646 passed; Integration 72 passed/29 skipped (3 SF2 AC4/AC5/AC9 pending T3/T6, rest later tasks); PersistenceIntegration 6 passed; AC1/2/3/6/7 specs green, fail-first by breaking code three ways; dotnet format clean; review PASS round 1; smoke = DI-resolved integration tests (no entry point yet, no screen)
- **T3** `75e4b46` Integration Suggestions 25 passed/29 skipped (later tasks' pending), LocatingAFieldTests 14 passed (fail-first on maxLength and rich-text-in-block); Unit 646 passed; dotnet format clean; review PASS round 2 (round 1: lint renames, RTE-in-block null value); smoke = integration tests, no entry point or screen yet
- **T4** `2b85f29` Build 0 errors; dotnet format clean; Unit 646 passed/17 skipped (pending); Integration 86 passed/29 skipped; review PASS round 2 (round 1: Attempt+operation status on service, failure details on write result, dedupe request, RequirementLevel rename); smoke = build and tests, types only, no entry point or screen
