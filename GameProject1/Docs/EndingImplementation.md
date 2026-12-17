# Village expansion and final battle

Approved specification: conversation plan, 2026-12-11. Implement five buildings (farm, warehouse, charcoal kiln, infirmary, beacon), six resources (grain, bread, charcoal, steel, herb, medicine), iron/steel weapons and steel armor. Use the costs, times and effects in the approved plan. Optional support buildings; beacon requires first normal battle victory. Two-wave final encounter: 3 guards (20 HP/4 attack), then boss (200 HP/12 attack, every third attack 24). Preserve damage between waves. Medicine heals 12; prepared equipment usable at intermission. Pause village simulation during encounter. Completion persists; normal raids continue.

Checkpoint: durable pre-guard snapshot separate from ordinary autosave; retry branches to a new run ID in the same campaign. V1 migration preserves source and defeated-run protection. Save all encounter phases, enemy attacks, outcomes and stats. Normal save resumes mid-encounter. New campaign and completion invalidate old checkpoints.

## Execution ledger

- Baseline for the ending tests was Unity 2021.3.6f1.
- Ruling: use a dedicated branch in the existing workspace rather than a second project checkout to retain the Unity import cache and deliver changes in the user's workspace.
- Tasks: (1) content/production/equipment, (2) final encounter, (3) durable checkpoint/migration, (4) UI/ending, (5) integration tests/build/review.
- Initial regression tests: new enum catalog and weapon bonuses must fail before implementation.

- Content RED observed: two expected failures (missing Farm; iron bonus 0 instead of 4). Initial content/storage run: 6/7 passed; fractional production interval validation exposed float precision and was changed to approximate equality.
- Ruling: expansion jobs can cancel only before their first output. This prevents retaining partial bread while recovering all ingredients. Legacy job rules remain unchanged.

## Implemented play flow

Use the lower-right **마을 공방 · 최종전** button. Its tabs provide construction, production, equipment/medicine, and the final expedition. These recipes reserve a free resident and the relevant station/material cards, and survive save/load. Warehouses add 15 capacity each, capped at three. Grain is an ingredient; bread feeds one resident. The brick factory turns stone into bricks. The tier 1 ore pack supplies both kinds of veins. Shop upgrades cost 20 and 50 gold. The [player guide](EndingPlayerGuide.md) lists the current production times, prices and pack contents.

Win an ordinary raid, build a beacon, finish outstanding jobs, and start the expedition in daytime. The game writes a separate checkpoint before creating three guards. Village time and production stop. Between waves, use prepared medicine and spare equipment; damaged armor does not refill for the boss. The boss's third attack attempt is a telegraphed double strike. Losing or abandoning the expedition allows restoring the pre-guard inventory and residents with a new run ID. Ordinary Continue restores the exact encounter instead.

Victory opens the ending and records clear day, survivors, and total kills. Continue the village or save and return to the menu. The completed campaign cannot start the final encounter again; ordinary raids continue. The beacon tab reopens the result. Completion removes the separate checkpoint and its backup only after the ordinary completed save succeeds.

## Save compatibility

The main file is `GameProgress.v2.json` in Unity's persistent data directory; the protected checkpoint is `FinalBattleCheckpoint.v2.json`. V1 imports only if V2 does not exist; its source remains intact. Failed legacy runs remain failed. Checkpoints are campaign-bound. The ordinary run's defeat marker cannot poison the checkpoint. A marked-defeated combat backup is eligible for checkpoint retry even if the final defeat snapshot is damaged.

## Validation evidence

- Initial content/storage and scene integration: 13 passed. Existing plus new regression suite before final review fixes: 62 passed.
- Final review found the corrupt-defeat-primary recovery case. Both that case and final-combat selling were reproduced by failing tests, fixed, and passed.
- Actual `TurnBattleManager` state machine, 1,000 deterministic seeds per loadout, full-health residents and damage retained between waves: 4 iron with 2 medicines = **980/1000**; 2 steel + 1 iron with 2 medicines = **901/1000**; 2 unarmed = **0/1000**. No duplicated combat algorithm is used. Presentation is skipped during repeated trials; the same production tick runs with presentation each frame.
- Scene tests isolate their save files and restore tutorial preferences; they do not replace the player's save.
- A 30–45 minute first-time human playthrough remains a playtest target, not a timing result established by these automated tests.
- The Unity 2021 / Test Framework 1.1.31 combined EditMode run can report a coroutine test passed without finishing its body after repeated Play Mode transitions. Missing screenshots exposed this. Final scene verification therefore launches each test in its own Unity process; do not rely on the earlier combined totals alone.
- All 43 scene cases (9 ending, 15 save/continue, 19 day/night) passed in isolated processes. The separate balance case completed all 3,000 actual-engine trials. The isolated runs reproduced and verified the selling API fix. An existing exact double equality assertion was relaxed to 1e-9 to allow JSON roundtrip rounding (observed difference below 1e-18 seconds).
- Runtime screenshots are under `Library/EndingImplementation/screens`. The card frame sizing was corrected after visual inspection; health/armor text now fits its card bounds for steel equipment.
- Final evidence: **67 tests passed** (23 unit/storage/tutorial cases, 43 isolated scene cases, 1 balance case). Unit report: `Library/EndingImplementation/final-unit.xml`; scene reports: `isolated-*.xml`; balance report: `balance-review.xml` / `balance.txt`. No failures remain. `git diff --check` is clean.
- Windows x64 build succeeded with Unity exit code 0 (`Logs/ending-windows-build.log`). Packaged player launched successfully, remained running through startup, and was closed. `Logs/ending-player-smoke.log` contains no error/exception. SHA-256 hashes of the existing V1 save, backup and defeat marker were unchanged after this check.
- Deliverables: `Builds/Ending/Windows/GameProject.exe` with its adjacent runtime data; `Builds/GameProject-Ending-Windows-x64.zip` includes the complete player and Korean play guide. Existing `Builds/Windows` and its previous ZIP were preserved.
- See [the Windows network check](NetworkCheck.md) for subsequent validation on Unity 2021.3.45f2.
