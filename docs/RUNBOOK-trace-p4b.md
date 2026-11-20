# RUNBOOK — P4b instrument run (v81c RPC pins + registry re-bracket)

> **Status: COMPLETED — RUN PASSED (2026-11-18).** Server r99b default, no flags; log
> `ClientLogs/x64dbg_TraceExecLogger_v81c_rpc_pins.txt` (11,262 lines). All sanity gates met:
> 65 RPC dispatches named, `tot=19013`/`17597` once each, `tot=774` present / `123841` zero (free
> r99b re-confirmation; ch6 `fully open` + checksum 21241939 in AOC.log, zero Mismatch), the 17
> plain tots + 67/5150/1508 present. **Every registry archive decoded by NAME** (one RPC per
> content block): plains 3-16 = `ClientReceiveSiegeSummary` x38, plain1 = `ClientUpdateGroup` +
> `ClientReceiveActionbarSlotPayload`, plain2 = `ClientReceiveStoragePayload`, plain16 tail =
> `RequestRegisterWithEACServer`, plain17 + WRAP1/WRAP2 = `ClientReceiveNodeSummary` x5, pd984 =
> `ReliableClientMoveResponsePacked` (not NetDormancy), pd986 = `ClientReceiveRequestedActiveWars`
> + `ClientReceiveOrgWarStats`. Camera pin: `ClientSetCameraMode` param FName = wire idx **759 =
> "Default"** (the r50 guesses were wrong). Table: `Debugging/output/v81c_ch3_registry_tables.md`.
> Original r99 text below (historical).

> Prepared 2026-11-18, server tree r99b. This is a TRACE run
> (x64dbg), not a gate A/B: the server runs the DEFAULT path with no flags. It closes the two
> open pins of the P4b kickoff: (1) the RPC FUNCTION NAME of every S->C RPC content block (the
> 17 registry plains + 2 wrapped windows + pawn delta 986), and (2) the camera h50
> `ClientSetCameraMode` packed-FName PARAM (the last 18 bits of login-constants debt).
> The archive geometry itself needed no run - the Nov-15 v81b trace already brackets all 19
> registry archives + 984/985/986 (see `Debugging/output/v81c_ch3_registry_tables.md`).

## Why one run closes three questions

`x64_bp_setup_v81c_rpc_pins.dd64` = the live-verified v81b set (8 sites, log prefix now V81C)
plus two IDA-grounded RPC-chain BPs (`AOCClient-Win64-Shipping.exe`, no rebase - addresses are
image-relative):

- `RPC` @ `0x3F33EFE` - inside `sub_3F33E80` (ReceivePropertiesForRPC) right after the
  FindObject result lands in `r14`: logs the function FName index/number + FunctionFlags +
  ParamSize + target object. **Every dispatched S->C RPC is named.** (An unresolved function
  prints one invalid-memory line - harmless.)
- `RPCRET` @ `0x3F34594` - right after the param deserializer `sub_44E4D20` returns: logs the
  first 24 bytes of the params buffer (`r15`) = the RPC arguments (for h50 this is the packed
  camera FName; for 986 the first param words pin the function independently).

## Run steps

1. **Rebuild, start the host** (standing rebuild law): `dotnet build AOC-ROTP-CS.sln`, verify
   `[HOST] BUILD STAMP: r99b ...` before login. No gate flags.
2. x64dbg attach per `docs/RUNBOOK-trace-capture.md` (Stage 6 flow), import
   `Debugging/x64_bp_setup_v81c_rpc_pins.dd64`, and start the TraceExecLogger capture to
   `ClientLogs/x64dbg_TraceExecLogger_v81c_rpc_pins.txt`.
3. Enter the world, **stay ~60 s** (the registry + pawn deltas ride the first seconds; the
   camera RPC + actionbar pushes ride the first minute), then exit.
4. Sanity greps on the saved log:
   - `V81C RPC ` lines: expected DOZENS (every S->C RPC; `ServerXxx` client sends do NOT match).
   - `V81C HDR ... tot=19013` and `tot=17597`: each exactly once (the wrapped windows).
   - `V81C HDR ... tot=774`: >= 1 (the ch6 GENERATIVE window now reads through the instrumented
     path - a free r99b re-confirmation). `tot=123841`: ZERO (the captured blob is gone).
   - the 17 plain tot values (3064/5153/3026/6020/3066/6036/3082/6084/3226/6100/3122/6380/1649/
     7589/1521/1557/1860) + `67`/`5150`/`1508` (pawn deltas) present.
5. `python -I Debugging/v81b_parse_ch3.py ClientLogs/x64dbg_TraceExecLogger_v81c_rpc_pins.txt`
   -> refreshes `Debugging/output/v81c_ch3_registry_tables.md` including the RPC table.
6. Hand the log + table back for the i2 decode (no further client work until the r100 A/B).

## Notes

- The registry streams are RPC-call content blocks (no FRepLayout WALK/LEAF/CNT lines fire
  inside them - confirmed against the Nov-15 trace), which is exactly why the RPC BPs are the
  right instrument here where the ch6 walker set was not.
- `{d:}` prints always read 8 bytes and are SIGNED decimals - the parser masks.
