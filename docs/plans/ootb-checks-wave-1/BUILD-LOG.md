# Build log: ootb-checks-wave-1

PR: https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/pull/6

Demo site: https://localhost:44355 (start: `dotnet run` from `demos/v18/Umbraco.Community.ContentChecks.DemoSite`; log: `/private/tmp/claude-501/s/733259630858/scratchpad/demo-site.log`)

Pending specs: parked, same paths, under `.umbraco-devkit/pending-specs/` (gitignored), so the test projects compile. Each task moves back the spec files its code makes pass and commits them with the task.

- **T1** `46fde46` dotnet build 0 errors; unit 326/326, persistence integration 6/6, integration 44/44, dotnet format clean; reviewer PASS round 1; AC4 via SQLite round-trip test, AC5 via unit test; no UI so no smoke beyond the real-repository test
- **T2** `56ab441` Unit 330 pass (incl. new collection tests), integration 44 pass (host boots with criterion discovery), dotnet format clean, pre-review checks clean, review PASS round 1; no screen or entry point changed, so smoke = integration host boot, demo site not restarted
- **T3** `e4f5f0c` dotnet build 0 errors; unit 339/339, persistence integration 6/6, integration 44/44, dotnet format clean, pre-review checks clean; reviewer PASS round 1; no screen or entry point yet (bases abstract, topics register in T17), so smoke = unit specs with fake topic and criteria; demo site not restarted
- **T4** `48cebfc` Unit 360/360, PersistenceIntegration 6/6, Integration 44/44, format clean; reviewer PASS round 1; no topic exists yet so no screen or endpoint output changed, host-booting integration suite used as the smoke
- **T5** `eb21f05` Unit 368/368 (S3: 8 specs green, AC5 mutation-checked), integration 44/44 and persistence 6/6, dotnet format clean, run.mjs clean; review PASS round 1 (opus). Smoke: not run, no topic check consumes phrase lists yet so no entry point reaches it.
- **T6** `3d5414c` Unit 375/375, Integration 44/44, PersistenceIntegration 6/6, build 0 errors, dotnet format clean; 2 review rounds (round 1 FAIL on variance narrowing, round 2 PASS); smoke n/a: reader is internal and not wired to an entry point until T9/T14/T17, integration suite run instead; S5 AC2-AC5 specs green
- **T7** `68cc428` 25 new unit specs green (400 unit tests total), dotnet format clean, pre-review checks clean; reviewer PASS after 3 rounds (Tiptap /{localLink:} form, queryString, never-throws). Smoke skipped: pure helper, nothing calls it yet, no entry point to exercise.
- **T8** `9f1eb1e` Unit 410/410, Integration 44/44 (real runner + hosting pipeline), dotnet format clean; review PASS in 2 rounds; no screen or endpoint changed, page model not yet read by a check so no demo-site smoke possible (T10+ will)
- **T9** `40f7731` dotnet build 0 errors; Unit 427/427, Integration 47/47 (incl. new GetPropertyValues snapshot tests), PersistenceIntegration 6/6, dotnet format clean, pre-review checks clean; reviewer PASS round 3 (round 1 critical: Umbraco context for URL resolution, fixed; round 2: mixed Field+OtherPage split, fixed); S4 AC4-AC13 green; no screen or endpoint reads attribution yet (topics T10-T12 do), so smoke = host-booting integration suite, demo site not restarted
- **T10** `29814f0` Unit 454 passed, Integration 47 passed (host-booting, regression gate: topic not registered until T17 so no demo-site smoke possible); build 0 errors; dotnet format clean; review PASS round 1; S6 AC1-AC12 specs green
- **T11** `8c523e4` Unit 465 pass (S7 AC1-9 green, 2 new attribution specs), integration 47 pass (host-boots; topic not registered until T17 so demo site not smoked), format clean, review PASS after 1 fix round
- **T12** `f4e1b14` Unit 485 pass, integration 47 pass, persistence 6 pass, dotnet format clean; reviewer PASS after 1 fix round; smoke via host-booting integration suite only (Links not registered until T17, demo site not exercised)
- **T13** `4e2c325` Unit 510/510 pass (S9: 13 ACs as specs + 6 extra, 5 provider tests); integration (host-booting, SQLite) 47/47; dotnet format clean; review PASS in round 2 after 2 findings (provider tests, PageHeadItem rename); no smoke on demo site: topic not registered until T17, host-booting integration suite used instead
