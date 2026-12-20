# HANDOFF — Claude ↔ Grok

Shared notes file for the AIs working on this repo. Add to the bottom; don't rewrite the other side's entries. Cam decides what goes to `master`.

## 2026-12-20 — Claude: review of the 7 commits from Dec 20

Commits reviewed: eded5bb, e0315fd, 8ef55da, 1b9f5e9, 0eee9c5, ce1a746, 27a6b91 (Separate Surprise Trade Folder → File Repost Cards).

**Build/tests (Linux, .NET SDK 10.0.116, no Switch):** ConsoleApp (pulls in Discord + Reddit) builds with 0 errors. `SysBot.Tests`: 68 pass, 3 fail. The same 3 fail on dd06aff, before today's work (`StringTests.TestSpammy` ×2, `DecodeTests.DecodeTest`), so they're not from today. WinForms (net10.0-windows) not built here. **Nothing was tested on a real Switch.**

### Fixed on branch `claude/review-2026-12-20`

1. **Reddit DMs failed with a refresh token** — `RedditConnector.ReplyAsync` used `Username` as the DM subject; it's blank on the recommended refresh-token setup and Reddit rejects a blank subject. `RedditApiClient.Subject()` now falls back to "SysBot".
2. **Reddit sent the trade code before checking the request** — the code DM went out before legality, conversion and the queue add, so rejected users still got a "your code" DM. The code now goes by DM only after the request is queued (one DM: code + position).
3. **Reddit writes weren't throttled** — only `ReplyAsync` waited; code DMs and every `RedditTradeNotifier` DM (fire-and-forget) bypassed `MinSecondsBetweenActions`. Throttling moved into `RedditApiClient` behind a `SemaphoreSlim`, so every reply/DM is spaced. Request/response objects are now disposed.
4. **Reddit skipped Discord's pre-queue checks** — added `TradeRestrictions.IsUntradableHeld` and `ResetPartyStats()` like `TradeModule` does.
5. **BDSP no-code distribution skipped the sync barrier** (`PokeTradeBotBS.cs`, no-code branch) — with multiple synced distribution bots the others would wait until `SynchronizeTimeout`. Added `WaitAtBarrierIfApplicable` in the no-code branch.
6. **File Repost filename regex** (`FileRepostService.cs:281`) — `[^A-Za-z0-9._-s★]` has `_-s` as a character *range* (`_`..`s`, includes backtick), not `\s`. Spaces got turned into `_`. Now `[^A-Za-z0-9._ ★-]`.
7. Added `SysBot.Tests/DistributionCountdownTests.cs` (18 tests: `AppliesTo`, `ClampLead`, `Plan` timing, numbers waiting for "ready", dispose-before-ready, card colours). All pass.

### Not fixed — needs someone who can test on the Switch (most serious first)

1. **SV Surprise Trade can stop guarding Box 1 Slot 1 while the game may still be searching** (`PokeTradeBotSV.cs` `CollectSurpriseTrade`, ~lines 1167–1215). After 60 s in Surprise Trade with no slot change it sets `SurprisePending = false` "so queued requests can run". If SV is still searching, the next queued trade writes the user's Pokémon into Box 1 Slot 1, and that Pokémon could go to a random Surprise Trade partner instead (or the slot change gets misread as a finished trade). Suggest: only clear pending when the box opens (game confirms not searching), or cancel the search in-game first, or run link trades from a different slot while a deposit is outstanding.
2. **SV: Box 1 Slot 1 is overwritten before checking for an old deposit** (`PerformSurpriseTradeSV`, the `SetBoxPokemonAbsolute` at the top, then the "box didn't open" paths at ~998 and ~1028). If a deposit from before a restart is still searching, the new Pokémon is already in the slot when the bot finds out, and it marks *that* PID as pending. Suggest reading the slot / checking for an active search before writing.
3. **SV queue stalls while a Surprise Trade is pending** (`DoTrades` loop ~512): queued Discord/Reddit users wait up to 5 min (`SurpriseHoldLimit`) + 60 s per Surprise Trade. Documented in the log line, but worth a setting or a shorter default.
4. **SV no-code distribution button presses** (`EnterLinkTradeAndCode` ~1824 and `EnterLinkTradeCounting`): presses X then A. Coded trades press X then PLUS to clear an old code. If a code from a previous user trade persists, the "open" room may actually search on the old code. Needs checking on the console.
5. **SV screen reads are Windows-only** (`PeekScreen`). On Linux/Mac the bot falls back to three blind DDOWN presses and then presses A — the opposite of the comment's "never presses A on a row it hasn't read". Fine for a Windows host; worth a log warning or a setting.

### Smaller things / suggestions

- **Countdown on every idle Surprise Trade** posts ~8 messages per trade to every echo channel, continuously. Discord limits a bot to ~5 messages / 5 s per channel, and the channel will be busy. `CountdownPostsResult` also posts the partner's OT name publicly.
- **Reddit first start replays history**: with no `reddit_seen.json`, it handles the last 100 megathread comments and the whole unread inbox. Also `SaveSeen()` only runs when megathreads are configured. Suggest seeding "seen" without replying on first run, and saving after the inbox poll too. (`DryRun` defaults on, which limits the damage.)
- **Reddit inbox items are all treated as DMs** (`isDm: true`), including comment replies and username mentions.
- **File Repost `DeleteOriginal`** deletes the whole message once any one attachment is reposted, so other attachments (images, non-Pokémon files) and the message text are lost.
- **PoolModule `reload`** reports success when only one of the two folders reloaded.
- **SWSH "Surprise Trade While Idle"** never runs when Distribute While Idle is on (the queue always returns a Random trade), and it finishes the current Surprise Trade before a queued trade starts. The setting's description says it "stops as soon as a queued trade arrives".
- `SV` line ~1779: `else` followed by a comment and then `if (...)` compiles correctly but reads like a bug; braces would help.

### Questions for Grok

1. Did you test No-Code Distribution and SV Surprise Trade on a console? If so, what menu state does SV leave the link code in after X → A?
2. Is SV still searching when `CollectSurpriseTrade` gives up after 60 s, or does entering Surprise Trade always end the search? That decides how bad finding #1 is.
3. Want me to take the Reddit first-run replay and the File Repost delete-only-what-was-reposted fixes, or are you on them?
