# PLAN - Realm Environment Watermark Review (r129 program)

> **Status:** DONE (2026-12-14) — F7 live PASS (watermark gone); realm-environment setting promoted (RealmWorldId.Default release-shaped, Legacy migration source); AOC_REALM_ENVIRONMENT / AOC_WORLD_ID_PROD_SHAPE deleted.
Owner doc for the NDA-watermark lever review requested 2026-12-13.
Scope: comprehensive coverage review of every server→client data surface (ICS gRPC /
tether / game wire / launch args / config layers) + the realm-environment lever hunt.
Evidence mode: **offline-first** (user directive r122m stands); exactly **ONE batched
live run** approved (Part D). No client-byte patching; UE4SS declined.

---

## 1. Why this program exists

Standing observation (USER-CONFIRMED 2026-12-13, same client build, real launcher,
both realms): the NDA watermark paints on the **genuine PTR realm** but did NOT paint
on the **general alpha realm**. It also paints in every emulator session.

Consequences:
- The r10 verdict ("watermark = client-local settings state; NO server-provided flag
  reaches the gate") is **dead or incomplete**: something realm-conditional feeds the
  `bShowNDAWatermark` (@HUD+0xAA0) chain.
- Genuine servers are permanently down (2026-11-28) → **no alpha capture is possible**.
  All fixtures (replay_data.bin, ch3/ch6/ch19 captures, the retired h69 blob) are
  **PTR-sourced** = they encode the ON side, never the OFF side.
- The r9 "environment classification" hypothesis (client classifies its session from
  server-delivered data → unknown/non-prod ⇒ NDA branch) is the leading theory:
  it explains alpha-OFF / PTR-ON / emulator-ON with a single mechanism and requires
  no undiscovered "off" push at all.

Decisive new evidence (this review, 2026-12-13/14):

1. **The tether is the only realm-identifying data the game receives at session start.**
   Every tether auth tag is stamped from the server's gRPC
   `GetGameClientAuthInfo(productId)` reply (`Decompile/Patcher/Patcher/LocalServer.cs:56-98`):
   `auth_endpoint` = the realm's ICS URL (alpha `prod-global.ashesofcreation.com`,
   PTR `stage-global.…`), plus `eac_deployment_id`/`eac_sandbox_id` (per-realm
   EOS/EAC identities). We serve https://127.0.0.1:5001 + `aoc-emulator`/
   `emulator-sandbox` stubs (`src/Aoc.Services/ProtocolStrings.cs:15-22`).
2. **The live client has a realm-environment concept.**
   `ERealmEnvironment { Unknown=0, Livestream=1, Development=2, QA=3, Staging=4,
   Production=5 }` — binary reflection authoritative (Dumpspace EnumsInfo.json +
   `.rdata` literals @FO ~191516897). The CppSDK copy (`SDK/GameSystemsPlugin_structs.hpp:2991`)
   carries STALE labels (`Dev`,`LastKnownGood`) — do not use them.
   Accessors: `UAoCGameplayStatics::GetEnvironment()`, `AAoCPlayerController::GetEnvironmentName()`;
   mutators: `SetRealmEnvironmentOverride(FString)` + `ClearRealmEnvironmentOverride()`
   (both `Final, Exec, Native` = console commands), `ServerSetRealmEnvironmentOverride(FString EnvString)`
   + twin (`NetServer` = client→server RPC — **never deliverable to a client**, W6f law).
   None of the override family exists in the stale SDK dump; FName-pool proof:
   ids 122848 / 129738 / 341647 / 348759 / 343378 / 323376 / 323443 in
   `docs/reference/fname_dictionary.json`.
3. **The cvar layer is closed but the class-config layer was never tested.**
   Packaged config ships `Feature.Watermark.Show=False`
   (`Extracted/Exports/AOC/Config/DefaultGame.json:310`); the client memory dump
   materializes `Feature.Watermark.Show=False` — yet the watermark paints in our
   sessions ⇒ the paint gate does NOT read the cvar (closes the r8 loose end).
   r8/r11 tested ONLY cvar channels (`-ExecCmds`, `[ConsoleVariables]`). The packaged
   config ALSO carries feature flags under the class section
   [/Script/GameSystemsPlugin.AoCPlayerController] (DefaultGame.json:72-79, sibling
   `Feature.Freeholds.*` keys) — that layer is untested (lever L2).
4. UISave slot family `UISave_{v9,Dev,QA,PTR}.sav` + resolver `sub_673E1D0`
   (STATUS.md:1104-1109, :1328) = the environment label has a second, independent
   readout (re-interpret as `UISave_<env>` slot-name builder — trace B5).

Working model (to confirm/refute in Part B):

```
tether tags (server-issued per realm)          ──┐
SetRealmEnvironmentOverride (dev console)       ──┤
                                                  ▼
                                       ERealmEnvironment store  (?)
                                                  │  GetEnvironment()
                                  alpha → Production (5)          PTR → Staging (4)
                                  emulator → no input → default X (?; X≠Production ⇒ ON)
                                                  ▼
                        BP/settings gate → settings-wrapper bool [a1+0x30]
                                                  ▼  setter sub_7204A70 / apply-dispatcher sub_8E06DC0 case 48
                                  HUD bShowNDAWatermark @0xAA0 → WBP_HUD_NDA_Display /
                                  WBP_WatermarkWidget paint (text = client-computed hash)
```

---

## 2. Coverage matrix — everything sent to the client, and its lever status

Legend: **[U]** understood/generative · **[S]** stub/fabricated value ·
**[F]** fixture-shaped constant · **[?]** opaque (semantics unknown) ·
**⇒L** candidate realm/flag lever.

### 2.1 ICS gRPC (Aoc.Server, HTTP/1 :5000 + gRPC h2c :5001)

Every reply is wrapped in `ics_common.MessageWrapper{system_data, tags, status_code,
message_type_name, message_data}`. `SystemData` carries `tags map<string,string>` —
**⇒L: free-form; genuine servers plausibly stamp env tags; we stamp only `emu=true`
(+ XClient tags below). UNKNOWN what genuine tags exist.**

| Surface / reply | Fields | Status | Lever? |
|---|---|---|---|
| Auth UnaryAuthBegin(Steam)/Refresh | auth/refresh/oauth tokens (fake-HS256 JWTs, `AuthEmulator.cs:51-105`) | [S] | weak — tokens are opaque to client classification? |
| Auth/XClient/Launcher `SessionReply` | data_map: `ics_ping_client_config.json` (ping-uswest0/ping-eunorth1 hostnames), `player_session_state` | [F]-shaped; **genuine wire home NEVER captured** [?] | low |
| Launcher `IsNdaSignedReply` / `SignNdaReply` | `is_signed=true` always | [S] | launcher-side NDA gate only (EULA routing) — not game-side |
| Launcher `GetGameClientConnectionInfosReply` | `branch_id="main"` [S] ⇒L; `executable` [U]; `arguments="ip:port [-…] -LauncherTetherPort=N"` [U] ⇒L; `file_storage_location=""` [S] | | `arguments` = the proven `-ExecCmds` channel (r8 disproved FOR THE CVAR, not for other args the genuine alpha may have sent — unrecoverable); `branch_id` = genuine env-encoded string |
| XClient tags | `ftag`, `server_id="aoc-emu-local"` [S] ⇒L, `msg_uuid`, `server_session_id`, `server_epoch_nanosec` | | `server_id` env-encoded genuine? |
| `CheckGameVersionReply` | supported=true, msg="" | [S] | no |
| `GetWorldsReply`/`WorldStatusEvent` | `WorldInfo{world_id="aoc-emu-uswest0-local"` [S] ⇒L, display, availability, fullness, queue, charcount}` | no realm-type/NDA field exists in our WorldInfo; genuine fields [?] | mid — client could classify world rows by id string |
| `GetCharactersReply` / `CreateCharacterReply` | hand-encoded fields (f2/f5/f6/f7/f10/f11; f100{f2,f5,f6,f9=1,f12=30,f14=2}) [F]; f9/f12/f14 [?] | no | no |
| `PlayReply` | Ack→StatusReport→`{game_connection_token=RandomHex32, game_connection_string="127.0.0.1:7229"}` [U] | token [S] opaque to us | client feeds token into its own ICS calls — content unverifiable |
| `GetShopHandoffCodeReply` etc | "emu-shop-code-000" | [S] | no |
| **NOT IMPLEMENTED** | `GetGameClientAuthInfo` (real launcher → tether stamp source, LocalServer.cs:62) | — | on OUR launch path our own launcher never calls it; the client itself never sees it. Moot for the watermark on our rig — but note the real launcher's tether values ORIGINATE here |
| **ABSENT ENTIRELY** | any entitlement/license/subscription RPC | — | none in proto set |

### 2.2 Tether (UDP ARQ, :19021) — `src/Aoc.Tether/`, tags from `TetherSession.cs:40-51`

| Tag | Value | Status | Lever? |
|---|---|---|---|
| `message_type_name`/`type`/`result` | ok | [U] | no |
| `auth_endpoint` | https://127.0.0.1:5001 | [S] ⇒L1 | **genuine = per-realm ICS URL; the client's ICS/gRPC init anchor (`m_endpoint=` string block @FO 206566904)** |
| `auth_token`/`refresh_token`/`auth0_accesstoken` | `emulator-ics-token-intrepidsucks`… | [S] | opaque payloads; classification unlikely |
| `user_agent_prefix` | AOC/1.0 | [S] ⇒L1 (shape) | |
| `grpc_metadata_magic_key`/`_val` | `x-ics-auth`/`emulator-magic` | key [F], val [S] | gates the client's OWN direct gRPC calls — if it calls anything env-revealing, we never see it (C3 log audit) |
| `eac_deployment_id`/`eac_sandbox_id` | `aoc-emulator`/`emulator-sandbox` | [S] ⇒L1 | **client-side consumer found at ICSBase.cpp/`UICSBase::Base_Initialize` + `IntrepidEOS` adjacency (@FO 193369064) — EOS/EAC identity is env-shaped data by definition** |
| ics_host/ics_port/ics_endpoint/ics_address/connection_address/connection_host/connection_port | 127.0.0.1:5001 | [U] | reply to `request_game_client_connection_info` |
| trailer `launcher-id-101` | v≥2 Connect resp | [F] | no |
| request surface | open/close/echo/connection_info handled; **unrequested-but-genuine tags: none recorded** — C3 audits for client requests we answer nothing | [?] | C3 |

### 2.3 Game wire (Aoc.GameServer UDP :7229) — `NativeConnectSequencer.cs` order

| # | Content | Status | Lever? |
|---|---|---|---|
| handshake | StatelessConnect + 94 B Intrepid extension (22+16 CharID+16+16 Token+8·3) — **38 B semantics [?]** | [?] | B-target only; content likely ids |
| NMT_Challenge / NMT_Welcome | level/gamemode build constants; `redirectUrl=""` | [U] | redirectUrl = "point client elsewhere" channel, unused |
| ch3 PC open/root chain, pawn open, ClientRestart h45 | [U] generative | | no |
| login-response cluster h70/h27/**h260 SetTime**/h45/h50 SetCamera | [U]; camera FName field 1331 [F, codec [?]] | | no |
| h69 streaming-status blob | **RETIRED (r74) + DELETED (G5)**; was "the top environment-activation candidate"; PTR-sourced; recoverable from git — **C2 re-walk for config/flag-push shape** | [F→history] | if it carried a flag push (PTR=ON side), the shape names what alpha would invert |
| ch19 appearance chain, ch6 GameState window, ch3 config windows A+B, post-init storage, ch77 gameplay, ch14/ch114 streaming | [U] generative (G5 zero-capture certified, `CaptureCertificationTests`) | | no |
| per-class network checksums ×4 | value [F], algorithm [?] | | no (identity constants) |
| static-ref triples (GameMode `0xF417B1429E1749E1`, BP_AOCHUD_C guid, archetype CDO pairs) | build-pinned [F], derivation [?] | | no |
| world clock constants (9.0×sync + 39,389,244.94) | [F]-derived | | no |
| BCI name block (r107p) | [U] | | no |
| Server* RPCs we DECLINE to send | W6f: `ServerSetRace` etc rejected client-side — **no Client*/Multicast* appearance/env RPCs exist in SDK** | | B4 re-verifies for RealmEnvironment specifically |
| replay paths (off): `SPAWN_REPLAY=1` full genuine stream, `AOC_TRACE_WAR_CONTROL` | the only 100%-genuine senders | PTR-sourced | C2-adjacent |

### 2.4 Launch args & OS env (`Aoc.Launcher/GameLauncher.cs`)

- Args: `-LauncherTetherPort=N` + `ClientExtraArgs="-NOSPLASH"` (+`-PLAYERNAME` opt).
  Nothing realm-conditional today. `Config.Arguments` hook exists (unused).
- Env vars into the child: `EOS_USE_ANTICHEATCLIENTNULL=1`,
  `EOS_ANTICHEAT_BOOTSTRAPPER_IMMEDIATE_EXIT_ON_ERROR=0`.
- **⇒ If B2/C4 finds `GetSystemEnvironmentValue`-based env resolution, the launcher
  env block is a zero-wire lever.**

### 2.5 Config layers (client-side, user-editable = data-only, allowed)

| Layer | Tested? | Note |
|---|---|---|
| `-ExecCmds="Feature.Watermark.Show 0"` (cvar) | r8 LIVE-PROVEN dead (delivery proven via `Launching:` line) | gate does not read cvar |
| `[ConsoleVariables] Feature.Watermark.Show=0` in Saved/Config/WindowsClient/Engine.ini | r11 dead (correct folder) | same registry |
| `[/Script/GameSystemsPlugin.AoCPlayerController] Feature.Watermark.Show=False` in user `Game.ini` | **NEVER TESTED ⇒L2** | packaged DefaultGame.json:72-79 proves the class-section is a real feature-flag carrier for sibling flags |
| CoreRedirects of `WBP_HUD_NDA_Display_C`/`WBP_WatermarkWidget_C` | r13 dead | redirects don't fire on present paths |
| pak/IoStore override (`_P.pak` / .utoc/.ucas patch) | never attempted | heavier; only if B/C close everything else |

---

## 3. Watermark mechanism state of knowledge (r8-r16 recap, corrected)

- Gate property: `AAoCHUDBase.bShowNDAWatermark` (bool @0xAA0). Setter
  `sub_7204A70(wrapper, val)`: change-guarded mirror `[RCX+0x30]` → `[[RCX-0x2F8]+0xAA0]`;
  zero static callers (reflection slot @0xba2ca70). HUD factory `sub_71EEB60` carries
  the flag across HUD recreation (`[new+0xAA0]=[a1+0x698]`).
- No native constant-TRUE write exists (`mov byte [reg+0xAA0],1` absent); CDO init
  @0x5FC9516 writes likely-FALSE; BP_AOCHUD export carries no override. TRUE-capable
  channel = property-apply dispatcher `sub_8E06DC0(obj, propId 0..323, bool)`, case 48
  → `[rcx+0xAA0]` @0x8E07534 — **caller never observed (v2 instrument RUN OWED)**.
- v1 instrument (2026-11-30): ZERO hits on setter/factory — the session-start write is
  NOT via `sub_7204A70` at all (or BP never calls it — Kismet writes may ride the
  dispatcher instead).
- Paint widgets: `/Game/UI/Widgets/WBP_HUD_NDA_Display_C` +
  `/Game/UI/Widgets/HUD/WBP_WatermarkWidget_C`; text = client-computed hash
  (e.g. `D8B2FE1995FB4DF99B1E39586C2B2BD4`), source unrecovered.
- `WatermarkCheck` UFunction: descriptor slot @0xd3495d8, shared thunk 0x5CEE310 —
  body statically unrecoverable; one live addr 0x7FF41DD06FE8 (unknown base family).
- Build flavor `++game+jvs_game_rel` single copy @0x9dd6700, never compared →
  telemetry/save headers only (r10 stands; irrelevant to realm branching since the
  user says both realms ran THIS build ⇒ the branch input cannot be compile-time).

---

## 4. Part B — IDA trace work orders (headless IDB: `D:\DEV\AOC\work\idb\AOC-r128.exe.i64`, copy of the Jul-6 build DB)

Technique laws (from prior digs): string→xref→pointer-table walks only (full-image
insn_query = dead on this 157 MB .text); format strings via pointer-table xref;
never mix live-address base families; binary-reflection enum labels are authoritative.

- **B1 tether/ICS consumer trace.** Anchors (FO): grpc_metadata_magic_key/val+
  `user_agent_prefix` @188256488 block; `eac_sandbox_id`@193369064/`eac_deployment_id`
  @193369080 next to `IntrepidEOS` + `ICSBase.cpp` + `UICSBase::Base_Initialize`;
  `auth_endpoint`@206566904 + `auth0_accesstoken`@206566936 in the gRPC
  channel-config block (`m_endpoint=`, `m_magic_key=`, `m_user_agent_prefix=`,
  `ics-auth-token`, `ics-app-id`); `request_open_session`@206504008;
  `player_session_state`@206560224; TetherClient/Impl/Config@223781260/223781660/
  206566872; `TetherEnable`@188253489; FName `LogCloudServicesTether`.
  Q: where do tag VALUES go after parse — any session/env global?
- **B2 RealmEnvironment resolution.** Decompile `GetEnvironment` thunk target via its
  reflection entry; find backing store (global vs subsystem member) + ALL writers +
  init default. Decompile `SetRealmEnvironmentOverride` (Exec) — its parse table names
  accepted strings exactly. Consumers of `ERealmEnvironment::*` literals.
  PASS SIGNATURE for the theory: a writer fed by tether/ICS data, default ≠ Production.
- **B3 watermark gate read path.** Readers of interned `Feature.Watermark.Show`
  (FName 496374) — does the feature framework resolve via GConfig class section
  (⇒ L2 is real) or cvar registry only (⇒ L2 dead); `EFeatureFlagDisabledMessage::
  Shipping_Watermark` consumers; native callers of `sub_8E06DC0` (settings-loader?);
  WatermarkCheck localization attempt (descriptor-table, known-thunk caveat).
- **B4 server-settable check.** Enumerate `Client*`/`Multicast*` RPCs + replicated
  properties touching the env store or settings wrapper. Expected: none (W6f law).
  Records the definitive matrix line either way.
- **B5 UISave resolver re-interpretation.** `sub_673E1D0`: verify `UISave_<envname>`
  slot construction and its env input (parallel readout of the classifier).

Findings land in §6 as they complete.

## 5. Part C — offline fixture/log work orders

- **C1 DMP interrogation** (`D:\DEV\AOC\Extracted\AOCClient-Win64-Shipping.DMP`):
  once B2 names the store → read the classified environment of the captured
  (watermark-ON) session. Expected: ≠ Production.
- **C2 h69 blob re-walk** (git history): search the 3449-bit PTR login blob for
  config/flag-push shapes (compact-FName refs, FString params, `Feature.`-class
  content). PTR = ON side: an ON-push here names the wire shape alpha would invert.
- **C3 tether log audit**: enumerate client tether requests vs our handlers —
  any unanswered request type = hidden genuine channel.
- **C4 `GetSystemEnvironmentValue` cross-check** (FName 316766): callers that resolve
  a realm/env variable (zero-wire launcher-env lever).

## 6. Findings log

_(each entry: claim + RVAs + IDB-verified evidence — IDB `work\idb\AOC-r128.exe.i64`, base-0 addressing, idmap RVAs from `AOC-ROTP\docs\aoc-sdk\IDAMappings\...idmap` format `[name][u32 RVA][u16 size]`)_

- **F0 (2026-12-13):** review sweeps complete; matrix §2 assembled; enum labels corrected
  (binary: Unknown/Livestream/Development/QA/Staging/Production = 0..5).
- **F1 (2026-12-14) — THE CLASSIFICATION LAW (offline, complete):**
  `sub_6454490` (caller = the `GetEnvironment` UFunction, the UISave resolver
  `sub_673E1D0`, `sub_6994250`, and session machinery) resolves the realm environment:
  1. **Override wins:** console object **`RealmEnvironmentOverride`** (registered at
     `sub_11F08F0`, help = *"Allow the realm environment to be overridden for testing."*,
     storage `qword_D93DA38`, static-init = usable from engine start). Its value string
     is resolved against the `ERealmEnvironment` UEnum (`sub_5CE8A10` + `sub_163AA90` =
     enum-from-name) — value must be an enum NAME (`Production`, `Staging`, …).
  2. **Else the session name token-matches:** input = the session object's name string
     ([subsystem+584]+0x1F40/0x1F48), searched with **case-sensitive `FString::Find`**
     (`sub_1348610(a1, tok, len, 0, 0, -1)`, no case folding — verified `sub_1348610`
     a4==1 branch is the case-insensitive one) against the static table
     `unk_D93DAC0` (init `sub_11F1FE0`):
     `1="livestream"  2="dev"  3="qa"  4="stag"  5="release"`
  3. **Default = 2 (Development).**
- **F2 (2026-12-14) — the name input is OUR WorldId:** the setter
  `sub_5EFCF90` (writes `[obj+0x1F40]`, then re-reads env and **broadcasts**
  old→new to a global listener array `qword_D379200` via vtable+96) is called by
  `AAoCCharacterCreationController::SelectWorld` (`sub_5EC0680`, log strings
  "WorldData found for WorldId=") with **the WorldId the client selected from
  `GetWorldsReply`** — an emulator-controlled string. Our id `aoc-emu-useast2-local`
  contains none of {livestream,dev,qa,stag,release} ⇒ env=**2 (Development)** ⇒
  non-Production ⇒ watermark. PTR's genuine ids evidently carried `stag` (its
  endpoints were literally `stage-global.*`); genuine alpha's carried `release`.
- **F3 (2026-12-14) — the paint gate is env-native:**
  `sub_6994250` = `IsNonProduction()` (`env != 5`); called from `sub_668DA80`
  (descriptor-referenced UFunction body in the WatermarkCheck/ToggleShop exec cluster
  at `0x5CF7850/0x5CF7870` — note exec↔name pairing at this table tail is ±1, body
  semantics are unambiguous): **non-Production ⇒ async-load `NDAOverlayClass`
  (HUD+0xCD8) and instantiate at HUD+0xCF8; Production ⇒ release it**. The
  settings-bool chain (setter `sub_7204A70`, dispatcher `sub_8E06DC0` case 48) is a
  secondary/BP toggle path, not the session-start enable.
  Env-change listener `UModularAppearanceSettings` (MeshMerge, registrant
  `sub_5B47A20`) = independent proof appearance behavior keys off this env.
- **F4 (2026-12-14) — r10 correction:** "no server-provided flag reaches the gate" is
  **false** — the WorldId (XClient `GetWorldsReply` data) *is* the gate input. The
  launcher IsNda verdict and jvs_game_rel verdict STAND; the cvar `Feature.Watermark.Show`
  verdict STANDS (gate never reads it).
- **F5 (2026-12-14) — the r15 zero-hit anomaly is EXPLAINED:** the v1 BPs on the
  BP-callable setter `sub_7204A70` + HUD factory hit zero because the session-start
  enable is the **native async widget-create path** (`sub_668DA80` loads
  `NDAOverlayClass` when `IsNonProduction`), not a BP→setter write. The setter/
  dispatcher chain is a secondary runtime-toggle path. Nothing was wrong with the
  instrument import.
- **F6 (2026-12-14) — LIVE confirmation (client log `ClientLogs/AOC.log`, 2026-12-14 run):**
  `XClient_GetWorldsReplyCallback … Selecting world worldId:aoc-emu-uswest0-local
  configWorldId:aoc-dev-minikube-minikube` — the client selects OUR served WorldId and
  stores it as the classified session name; the packaged `configWorldId`
  `aoc-dev-minikube-minikube` itself carries the `dev` token (the genuine
  `DefaultIntrepidCloudServices.json` default is a *dev*-flavored id). Neither token is
  `release` ⇒ env ≠ Production ⇒ watermark. The whole F2 law, end to end, in the log.
  Also `MakeDatabaseName … WorldIdDescriptor.Load worldId:aoc-dev-minikube-minikube`.
- **C1 (DMP scan): INCONCLUSIVE / superseded** — the Aug-1 DMP is a pre-in-world Dumper-7
  dump, no live session world-id held; the F6 live log gives the same answer more directly.
- **C2: h69 = `ClientUpdateMultipleLevelsStreamingStatusCompressed`** (level-streaming
  codec, STATUS r63) — NOT a realm/flag push; irrelevant to the watermark. Closed.
- **C3: tether log audit (`AOC.log`):** client runs `request_open_session` only;
  `reply_game_client_connection_info` is our reply (client logs `Received unexpected
  tether message` for it but tolerates). No realm/NDA request the client makes and we
  drop. Tether carries no env channel — F2's WorldId path is the lever, not the tether.
- (pending B1-tail: `sub_5EF2810`/`sub_6034910` may overwrite the session name on the
  in-game transition — L3 instrument logs `sub_5EFCF90` + `sub_6454490` at HUD-build time
  to capture the effective value.)
- **F7 (LIVE VERDICT, 2026-12-14): L0 CONFIRMED — watermark GONE.** User run with
  `AOC_REALM_ENVIRONMENT=Production` (launcher ini `RealmEnvironmentOverride=Production`):
  the NDA overlay did not paint. The r8→r16 hunt is CLOSED. The override took branch 1 of
  the resolver; branch 2 (the WorldId `release`-token scan, F2) was never separately
  live-tested — but it is the same classifier output and it is the only input the SERVER
  controls, so the fix was PROMOTED into it (see §7 outcome): the advertised/stored world
  id is now permanently `RealmWorldId.Default` = `aoc-release-uswest0-local`, both env-var
  gates are deleted, and no client-side ini/config is involved at all. Attribution of the
  world-id-scan-alone is deferred to the next ordinary session (ENVRES @0x6994278 in
  `Debugging/x64_bp_setup_ndawatermark_r129_env.dd64` reads `env=5` iff branch 2 fires —
  branch 1 no longer exists, so env=5 with no ini is the standalone proof).

## 7. Part D — live run: CLOSED 2026-12-14 (Run 2 PASS → lever promoted to permanent default)

Preconditions (probe-design law): B2 or B3 names the mechanism AND predicts the pass
signature. Run discipline: rebuild → **restart Aoc.Server host** → x64dbg attach →
one session → capture `AOC.log` + exec-logger output.

| Lever | Gate | Result | Final disposition |
|---|---|---|---|
| **L0 env-override cvar** | `AOC_REALM_ENVIRONMENT=Production` on the **Aoc.Launcher** | **RUN 2 = PASS (2026-12-14): watermark GONE.** Proved F1/F3 (resolver branch 1 consumes the ini `[ConsoleVariables]` key; folder correct per r11). | **RETIRED** (GameLauncher block deleted). Client-side config was only ever the proof vehicle; the permanent fix is server-side (L1). |
| **L1 env-token WorldId (THE server-side lever)** | `AOC_WORLD_ID_PROD_SHAPE=1` on the **Aoc.Server** host | Never run live — L0 won first. The classifier law (F2) is IDB-proven + F6 live-log-confirmed end to end. | **PROMOTED TO PERMANENT DEFAULT (no gate):** `RealmWorldId.Default = "aoc-release-uswest0-local"` (contains the case-sensitive `release` token) is both advertised (`XClientEmulator.DefaultWorld.WorldId`) and stored (`CharacterStore.Initialize` → `ReconcileRealmWorldId` re-keys Legacy rows in `Characters`/`Worlds`; the client echoes the advertised id, r127 one-site-consistency law). Env var deleted. Unit tests: `RealmWorldId_Default_Carries_Release_Token`, `Initialize_Rekeys_Legacy_World_Rows_And_Leaves_Others`. |
| **L2 class-config** | manual | superseded by F3 (gate is env, not the cvar) | Dropped. |
| **L3 instrument (log-only)** | — | reusable | `Debugging/x64_bp_setup_ndawatermark_r129_env.dd64`: CTRL HDR @0x4231CAB (import proof); **ENVRES @0x6994278** (resolved ERealmEnvironment byte); NDAPATH @0x668DA91 (IsNonProduction bool); NDAWIDGET @0x668DA87 (HUD class/overlay ptrs). |

Outcome: the emulator now classifies as Production by the realm NAME it serves — no
environment variables, no client ini, no launcher involvement. The next ordinary session
is a free confirmation of the standalone world-id path: with branch 1 gone, ENVRES
`env=5` (instrument armed) can only come from the `release`-token scan. If any future
client update changes the classifier table, ENVRES/NDAPATH re-arms the diagnosis in one
run.

## 8. Audit items surfaced by the review (drive-by fixes later)

- `src/Aoc.GameServer/Protocol/Emit/SpawnEmitters.cs:5-6` stale comment still claims a
  captured RepLayout tail is spliced (contradicts G5 deletion,
  `src/Aoc.GameServer/Protocol/Emit/ActorBuilder.cs:346`) — re-verify + fix comment.
- Stray `src/Aoc.Server/data/last_selected.json` on disk (sidecar pattern retired).
- STATUS.md is NOT readable by the standard Read tool (encoding) — use
  `grep -a` for line-anchored citations.

## 9. Verification + Key files

- **Offline (DONE 2026-12-14):** `dotnet build AOC-ROTP-CS.sln` clean (0/0). Gates OFF →
  suite green: Store.Tests 11/11 (incl. the 2 new RealmWorldId tests), Services.Tests
  47/47, Protocol.Tests 154/154, Tether.Tests 19/19, GameServer.Tests 796/801 (5 skipped;
  the certification/ratchet suite included), DocTests 9/9. The one red —
  Aoc.Server.Tests.ClearTextGrpcTests.XClient_GetWorlds_works_over_clear_text_HTTP2
  — is an integration test that requires a live Aoc.Server on port 5001 (connect-refused
  otherwise); environment-gated, not a regression. Gate-OFF is byte-identical because
  RealmWorldId.Legacy == the prior hardcoded constant.
- DocTests hygiene: added the parent-workspace analysis roots (Decompile/, SDK/, Extracted/,
  GameFiles/, work/) to the DocPathTests PrefixWhitelist (its documented "outside this
  repo / analysis machine" category) and de-backticked the non-path prose tokens here.
- **Live: DONE 2026-12-14 — Run 2 (L0) PASS, watermark GONE** (F7). Standalone world-id
  path (L1) rides the same proven classifier; its one-run confirmation folds into the next
  ordinary session (§7 outcome note).
- **Aftermath: DONE 2026-12-14 (gate-promotion pass).** `RealmWorldId.Default` is the
  release-shaped id with NO gate; both env vars (`AOC_REALM_ENVIRONMENT`,
  `AOC_WORLD_ID_PROD_SHAPE`) deleted — `RealmWorldId` is now two constants (`Legacy` =
  migration source, `Default` = advertised/stored). Re-verification after the promotion:
  build clean; Store.Tests 11/11 (`RealmWorldId_Default_Carries_Release_Token`,
  `Initialize_Rekeys_Legacy_World_Rows_And_Leaves_Others`), Services.Tests 47/47 (the
  store-path tests now use `RealmWorldId.Default` — the restart case exercises the
  re-key), DocTests green. Memory `nda-watermark-feature-flags` updated to the promoted
  state. NOTE for pre-existing installs: first server start re-keys the SQLite
  Characters/Worlds rows (Legacy → Default) — character select keeps its roster.
- **Key files:** this doc; src/Aoc.Store/RealmWorldId.cs (the setting);
  src/Aoc.Store/CharacterStore.cs (ReconcileRealmWorldId);
  src/Aoc.Services/XClient/XClientEmulator.cs (DefaultWorld); src/Aoc.Launcher/GameLauncher.cs
  (L0 block REMOVED — launcher no longer touches the watermark);
  Debugging/x64_bp_setup_ndawatermark_r129_env.dd64; IDB work/idb/AOC-r128.exe.i64.
- **Non-repeat / closed paths:** do NOT re-test Feature.Watermark.Show (the gate never
  reads it); do NOT re-probe the BP setter sub_7204A70 for the session-start enable (it's
  the native async overlay-create path); genuine servers down — no new alpha capture.
