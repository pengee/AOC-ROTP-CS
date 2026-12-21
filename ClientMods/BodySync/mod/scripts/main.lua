--[[
BodySync v1.1.0 (2026-12-21) - CLIENT-SIDE body-mirror fixer for the AOC-ROTP emulator.
Complement to the r131 server-side closure (Debugging/ord4_reader_runbook.md "r131 RUN VERDICT"):
non-Kaelar world bodies are unreachable from server-emitted DATA (every shipped SAII row's cell0 is
KaeM); the ONLY client-legal resolver, UBaseModularAppearanceComponent::AsyncInitSharedAppearanceInfo
(sub_5FFECF0), reads the NON-replicated mirror bytes comp+0x782 (Gender) / comp+0x783 (Race) whose
setters are server-family-gated (sub_56F0EC0, final since r129b). This mod writes those two bytes
directly from the ALREADY-REPLICATED BCI identity (UCharacterInfo.Race/Gender, Net+RepNotify, landed
live r129b/r139) and then watches for a NATURAL AsyncInit re-fire (3x/session, r130 R3) to apply.

Physics + citations: ClientMods/BodySync/README.md. Iteration ladder: VERSIONS.md.

=== THE r146 FORK LAW (why v1.1.0 exists; Debugging/bodysync_gt_av_r146.md) ===============
v1.0.0 attempt 3 (2026-12-21 09:28): every stage passed (S0, S1 comps=6 RELEASED, first worker
tick +54s, 'S2 BIRTH ... constructed') and 5 ms later the process died: 0xC0000005 READ of 0xC at
UE4SS.dll base 0x7FFE49640000 + 0xB0A64A, stack all UE4SS lua-exec frames. Same subsystem as
R111K's two deterministic AVs (UE4SS+0xB0C10E, 2026-12-01), whose same-evening fix was the LIVE ini
HookEngineTick=0. LAW: UE4SS Lua must NEVER do object work on the game thread on this build.
Every live-verified object read (Ord4ReaderMod, Nov 2026, dozens of boots) ran on the ASYNC LUA
THREAD after the +30s gate: FindAllOf, property-name access incl. structs/arrays,
GetOuter():GetFName(), FName ToString, pi.Race/pi.Gender. v1.1.0 therefore:
  * ONE LoopAsync(1000) cadence: sentinel (count-only) until released, then the worker.
  * BANNED from the hot path (ScriptCall/UFunction-style, never proven on this fork):
    GetWorld(), StaticFindObject('/Script/Engine.GameplayStatics'):GetPlayerController(...),
    GetClass()/GetName(), GetPathName(). Resolution uses ONLY Ord4-proven primitives:
    FindAllOf + NotifyOnNewObject objects -> comp:GetOuter() -> owner FName string match.
  * THE LIVE ini MUST RUN HookEngineTick = 0. LoopInGameThreadWithDelay registration sits behind
    CONFIG.USE_GT_WORKER=false below - do not arm it without re-reading the r146 forensics.
  * THE LAST UNPROVEN CALL is RegisterCustomProperty (never once exercised - the v1 crash landed
    before its completion line, so it is also a suspect). It is now a CHECKPOINTED stage:
    'STEP RCP-BEGIN' before the first call and 'STEP RCP k/N cls=... ok/FAIL' after EACH call, so
    the last line before any future crash names the exact culprit. Falsifiers: VERSIONS.md v1.1.
State machine, stages S0..S5 + VERDICT, idempotency and self-healing semantics are unchanged from
v1.0.0 - only the thread architecture and the resolution primitives moved.
]]

local VERSION = 'v1.1.0'
local P = '[BodySync] '
local LOAD_T = os.time()

-- ============================ CONFIG (edit freely, hot-reloadable) ============================
local CONFIG = {
    ENABLED          = true,   -- master toggle; false = S0 line then total silence
    FORCE_RACE       = nil,    -- A/B override: 0..8 (ECharacterRace) - nil = use replicated BCI
    FORCE_GENDER     = nil,    -- A/B override: 0..1 (ECharacterGender)
    WARMUP_S         = 30,     -- R111K law: no object work before load + this
    STABLE_TICKS     = 5,      -- sentinel: appearance-component count >=1 held this many 1s ticks
    LOOP_MS          = 1000,   -- the ONE LoopAsync cadence (sentinel -> worker after release)
    WORKER_START_DELAY_S = 10, -- worker idles this long after sentinel release (R123 rhythm)
    WATCH_S          = 240,    -- post-write window waiting for a NATURAL re-resolution
    HEARTBEAT_TICKS  = 30,     -- ~30s cadence on the 1000ms loop
    AUTO_RETRIGGER   = false,  -- v1 default: natural re-init ONLY (v2 decides, see VERSIONS.md)
    RETRIGGER_AFTER_S= 45,     -- v2: seconds after write before an auto re-trigger would fire
    USE_GT_WORKER    = false,  -- r146 FORK LAW: THE LIVE INI MUST RUN HookEngineTick = 0.
                               -- LoopInGameThreadWithDelay executes Lua ON THE GAME THREAD and its
                               -- first object tick AV'd inside UE4SS.dll (+0xB0A64A READ null+0xC)
                               -- on 2026-12-21 (Debugging/bodysync_gt_av_r146.md; R111K
                               -- UE4SS+0xB0C10E, Dec-1, same subsystem). Setting this true REQUIRES
                               -- HookEngineTick=1 = re-arming the killer mechanism. Leave false.
    ALLOW_RETRIGGER_CONSOLE = false, -- v1.1 gate: OnRep_SharedAppearanceInfo() is a UFunction call
                               -- (ScriptCall) - banned-by-law-adjacent; v2 must re-qualify it
                               -- against r146 before this flag may be flipped on.
    MIRROR_GENDER    = 0x782,  -- live-verified r128/r129b (rawm 8B at comp+0x782, LE byte0)
    MIRROR_RACE      = 0x783,  -- live-verified r128/r129b (rawm LE byte1)
    MIRROR_CTX       = 0x784,  -- read-only context dword (byte@0x784 low bit expected 0x08, r130)
}
-- ==============================================================================================

local RACE_NAMES  = { 'Kaelar', 'Vaelune', 'Vek', 'Renkai', 'Empyrean', 'Pyrai', 'Dunir', 'Nikua', 'Tulnar' } -- ECharacterRace 0..8 (SDK GameSystemsPlugin_structs.hpp:764)
local RACE_ABBR   = { 'Kae', 'Vae', 'Vek', 'Ren', 'Emp', 'Py', 'Dun', 'Nik', 'Tul' }
local GENDER_NAMES= { 'Male', 'Female' }

-- Selector OWORD-pair table, r130 "SELECTOR + CHAIN FULLY CRACKED" (cell = (pair-67)/2).
-- DIAGNOSTICS ONLY - the mod never computes cells; it writes the two mirror bytes and the game's
-- own sub_61D8260 does the selecting.
local PAIRS = {
    [0] = { [0]=67, [1]=71, [2]=87, [3]=83, [4]=91, [5]=95, [6]=75, [7]=79, [8]=99 },
    [1] = { [0]=69, [1]=73, [2]=89, [3]=85, [4]=93, [5]=97, [6]=77, [7]=81, [8]=101 },
}

-- Runtime name oracle, r130 R2 (RGA record Guid -> body, name-validated 3/3 in-world).
-- Keys are in hx16() form: '0x' + 16 uppercase hex digits.
local ORACLE = {
    ['0x000062598D32567E'] = 'KaeM',
    ['0x000062BB12A256C1'] = 'VekF',
    ['0x000062B1A23E5698'] = 'RenM',
}

local COMP_CLASS_PATH = '/Script/GameSystemsPlugin.CharacterAppearanceComponent'
-- ONE concrete class, three properties = 3 registrations (r146 brief: minimal surface; the v1
-- base-class double-registration is removed - RegisterCustomProperty is the last unproven call,
-- every needless invocation is a crash candidate. The concrete class is what FindAllOf returns.)
local CUSTOM_PROP_CLASSES = { COMP_CLASS_PATH }

-- r146 resolution law: local pawns appear as outer FName 'PlayerPawn_C_*' (r128 log quote);
-- creators are CharacterCreatorActor (r130/R111K era Ord4 dump saw them); CDO/archetype outers are
-- 'Default__...'. Matches are against GetOuter():GetFName():ToString() ONLY (proven primitive).
local PAWN_ACCEPT_HINTS = { 'PlayerPawn', 'PlayerCharacter' }
local MENU_CLASS_HINTS  = { 'Creator', 'Creation', 'CharacterCreator', 'ogin', 'obby', 'review', 'pectat', 'Default__' }

-- --------------------------------------------------------------------------------------------
-- tiny helpers (patterns lifted from Ord4ReaderMod v5.3 - the LIVE-VERIFIED-ON-LUA-THREAD mod)
-- --------------------------------------------------------------------------------------------
local SEEN = {}
local ERRS = {}

local function err1(key, msg)
    if ERRS[key] then return end
    ERRS[key] = true
    print(P .. 'ERR(' .. key .. '): ' .. tostring(msg))
end

local function say(key, line)
    if SEEN[key] then return end
    SEEN[key] = true
    print(line)
end

local function say_every(key, secs, line)
    local now = os.time()
    local last = SEEN[key]
    if last and (now - last) < secs then return end
    SEEN[key] = now
    print(line)
end

local function bnum(v)
    if v == nil then return nil end
    local n = tonumber(v)
    if n == nil then n = tonumber(tostring(v), 16) end
    if n == nil then return nil end
    n = math.floor(n)
    if n < 0 then n = n + 2 ^ 64 end
    return n
end

local function hx16(v)
    local n = bnum(v)
    if n == nil then return '?' end
    return string.format('0x%016X', n % (2 ^ 64))
end

-- GetFName():ToString() - THE proven Lua-thread name primitive (Ord4 fname_str, dozens of boots).
-- v1.0.0's GetPathName()/GetClass():GetName() calls are dropped: never proven on the Lua thread
-- (they sit in the exact window where the v1 crash occurred, 5 ms after the first name calls).
local function fstr(f)
    local ok, s = pcall(function() return f:ToString() end)
    if ok and type(s) == 'string' then return s end
    return '?'
end

local function oname(o)
    if o == nil then return 'nil' end
    local ok, s = pcall(function() return fstr(o:GetFName()) end)
    if ok and type(s) == 'string' then return s end
    return '?'
end

local function try_prop(o, name)
    if o == nil then return nil end
    local ok, v = pcall(function() return o[name] end)
    if not ok then err1('prop:' .. name, v); return nil end
    return v
end

local function first_non_nil(o, names)
    for _, n in ipairs(names) do
        local v = try_prop(o, n)
        if v ~= nil then return v, n end
    end
    return nil, nil
end

local function race_label(r)
    if r == nil then return '?' end
    return tostring(r) .. '(' .. (RACE_NAMES[r + 1] or 'OUT-OF-RANGE') .. ')'
end

local function gender_label(g)
    if g == nil then return '?' end
    return tostring(g) .. '(' .. (GENDER_NAMES[g + 1] or 'OUT-OF-RANGE') .. ')'
end

local function expected_pair(g, r)
    local row = PAIRS[g]
    if row == nil then return nil end
    return row[r]
end

local function expected_label(g, r)
    local pair = expected_pair(g, r)
    if pair == nil then return '?' end
    local cell = math.floor((pair - 67) / 2)
    return (RACE_ABBR[r + 1] or '?') .. (g == 1 and 'F' or 'M') .. '-cell' .. cell
end

-- struct-with-Name/Guid readers (FAppearanceInfoId / FRaceGenderAppearanceId shapes; Ord4 read_doid
-- pattern - proven on the Lua thread incl. struct fields in Nov 2026)
local function read_id_struct(o, prop)
    local s = try_prop(o, prop)
    if s == nil then return nil end
    local out = { name = '?', guid = '?' }
    pcall(function() out.name = fstr(s.Name) end)
    pcall(function() out.guid = hx16(s.Guid) end)
    return out
end

local function skeleton_name(comp)
    local sk = try_prop(comp, 'Skeleton')
    if sk == nil then return 'nil' end
    return oname(sk) -- GetFName-based (Ord4 obj_name pattern)
end

local function name_matches(n, hints)
    if n == nil then return false end
    for _, h in ipairs(hints) do
        if string.find(n, h, 1, true) then return true end
    end
    return false
end

-- --------------------------------------------------------------------------------------------
-- state
-- --------------------------------------------------------------------------------------------
local S = {
    released = false, release_t = 0, stable = 0, async_ticks = 0, worker_ticks = 0,
    worker_started = false,
    props_state = 'untried',        -- untried | ok | failed
    pawn = nil, comp = nil, bci = nil,
    pawn_key = '', comp_key = '', bci_key = '',
    births = {}, births_logged = 0, seen_comps = {}, -- seen_comps: persistent birth union for scans
    phase = 'INIT',                 -- INIT | WAIT_IDENTITY | WRITTEN_WATCH | APPLIED | DEADLINE | WRITE-FAIL
    base_rga_name = '', base_rga_guid = '', base_skel = '',
    wrote_at = 0, wrote_g = nil, wrote_r = nil,
    retrigger_fired = 0,
    ident_seen_at = 0, verdicts = 0,
    force_race = CONFIG.FORCE_RACE, force_gender = CONFIG.FORCE_GENDER,
}

-- --------------------------------------------------------------------------------------------
-- CHECKPOINTED custom-property registration - the ONLY still-unproven call in this mod (r146).
-- print() is line-flushed to the UE4SS log, so the LAST 'STEP RCP ...' line before any future
-- crash names the exact culprit call. If a crash boot ends at 'STEP RCP-BEGIN' or 'STEP RCP k/N',
-- RegisterCustomProperty is dead on this fork -> VERSIONS.md v1.2 (other raw-byte mechanism or
-- the client-mod path closes as infeasible).
-- --------------------------------------------------------------------------------------------
local function ensure_props()
    if S.props_state ~= 'untried' then return S.props_state == 'ok' end
    local defs = {
        { name = 'BodySyncGender', typ = PropertyTypes.ByteProperty, off = CONFIG.MIRROR_GENDER },
        { name = 'BodySyncRace',   typ = PropertyTypes.ByteProperty, off = CONFIG.MIRROR_RACE },
        { name = 'BodySyncCtx',    typ = PropertyTypes.IntProperty,  off = CONFIG.MIRROR_CTX },
    }
    local plans = {}
    for _, cls in ipairs(CUSTOM_PROP_CLASSES) do
        for _, d in ipairs(defs) do
            plans[#plans + 1] = { cls = cls, d = d }
        end
    end
    print(P .. 'STEP RCP-BEGIN (' .. tostring(#plans) .. ' RegisterCustomProperty calls - checkpointed; if this boot dies with a STEP RCP line as the last output, RCP is the culprit - VERSIONS.md v1.1.0 FAIL-A -> v1.2)')
    local all_ok = true
    for k, pl in ipairs(plans) do
        local ok, err = pcall(RegisterCustomProperty, {
            ['Name'] = pl.d.name,
            ['Type'] = pl.d.typ,
            ['BelongsToClass'] = pl.cls,
            ['OffsetInternal'] = pl.d.off,
        })
        print(P .. 'STEP RCP ' .. k .. '/' .. #plans .. ' cls=' .. pl.cls .. ' prop=' .. pl.d.name
            .. ' @0x' .. string.format('%X', pl.d.off) .. ' ' .. (ok and 'ok' or ('FAIL: ' .. tostring(err))))
        if not ok then all_ok = false end
    end
    S.props_state = all_ok and 'ok' or 'failed'
    print(P .. 'S3 custom props registered: BodySyncGender@0x' .. string.format('%X', CONFIG.MIRROR_GENDER)
        .. ' BodySyncRace@0x' .. string.format('%X', CONFIG.MIRROR_RACE)
        .. ' BodySyncCtx@0x' .. string.format('%X', CONFIG.MIRROR_CTX) .. ' ok=' .. tostring(all_ok))
    return all_ok
end

local function mirror_get(comp)
    local g = bnum(try_prop(comp, 'BodySyncGender'))
    local r = bnum(try_prop(comp, 'BodySyncRace'))
    local ctx = bnum(try_prop(comp, 'BodySyncCtx'))
    local ctx_low = nil
    if ctx ~= nil then ctx_low = ctx % 256 end
    return g, r, ctx_low
end

local function mirror_set(comp, g, r)
    local ok1, e1 = pcall(function() comp.BodySyncGender = g end)
    if not ok1 then err1('write:gender', e1) end
    local ok2, e2 = pcall(function() comp.BodySyncRace = r end)
    if not ok2 then err1('write:race', e2) end
    return ok1 and ok2
end

-- --------------------------------------------------------------------------------------------
-- r146 resolution: FindAllOf(+births) -> comp:GetOuter() -> FName string match -> outer IS the
-- pawn. NO GetWorld, NO GameplayStatics, NO GetClass/GetPathName (safe-API law). Single-player
-- world on the emulator: first-match + identity-sanity (never 0/0) keeps it local.
-- --------------------------------------------------------------------------------------------
local function find_local_pair()
    local comps = nil
    local ok, r = pcall(FindAllOf, 'CharacterAppearanceComponent')
    if ok then comps = r end
    local list = {}
    if comps then for i = 1, #comps do list[#list + 1] = comps[i] end end
    for i = 1, #S.seen_comps do list[#list + 1] = S.seen_comps[i] end -- birthed comps stay scannable
    if #list == 0 then return nil, nil, 'no appearance components yet' end
    local scanned = 0
    local done = {}
    for i = 1, math.min(#list, 32) do
        local comp = list[i]
        local outer = nil
        local ook = pcall(function() outer = comp:GetOuter() end)
        if not ook then err1('GetOuter', outer) end
        local onm = oname(outer)
        if done[onm] then
            -- same outer seen already this scan (FindAllOf x births union duplicate) - skip
        else
            done[onm] = true
            scanned = scanned + 1
            -- one log line per distinct outer name = the boot-time falsifier for name drift
            if onm ~= '?' then
                say('SCAN' .. onm, P .. 'S3 SCAN outer=' .. onm
                    .. (name_matches(onm, MENU_CLASS_HINTS) and ' [skip: menu/creator/CDO]'
                        or (name_matches(onm, PAWN_ACCEPT_HINTS) and ' [MATCH: pawn]' or ' [skip: not pawn-hint]')))
            end
            if onm ~= '?' and not name_matches(onm, MENU_CLASS_HINTS) and name_matches(onm, PAWN_ACCEPT_HINTS) then
                return outer, comp, nil -- first match wins (single-player world; identity guard below)
            end
        end
    end
    return nil, nil, 'no pawn-hint outer among ' .. scanned .. ' components (see S3 SCAN lines)'
end

local function on_first_resolve(pawn, comp, bci)
    local saii = read_id_struct(comp, 'SharedAppearanceInfoId')
    local rga = read_id_struct(comp, 'RaceGenderAppearanceId')
    local g, r, ctx = mirror_get(comp)
    print(P .. 'S3 RESOLVE pawn=' .. oname(pawn) .. ' comp=' .. oname(comp) .. ' bci=' .. oname(bci))
    print(P .. 'S3 STATE saii=' .. (saii and (saii.guid .. ' name=' .. saii.name) or '?')
        .. ' rga=' .. (rga and (rga.guid .. ' name=' .. rga.name) or '?')
        .. ' skeleton=' .. skeleton_name(comp))
    print(P .. 'S3 MIRROR raw: gender@0x782=' .. tostring(g) .. ' race@0x783=' .. tostring(r)
        .. ' ctx@0x784&0xFF=' .. tostring(ctx) .. ' (expect 0/0 + ctx 0x8 on an untouched pawn; r130 rawm decode)')
    if saii and saii.guid and saii.guid ~= '?' and saii.guid:upper() ~= '0x5429E4D51CE60000' then
        print(P .. 'S3 NOTE saii != CAPTURED-CONSTANT row1 0x5429E4D51CE60000 (r131/r139) - cross-check host console ORD4 line')
    end
end

local function reset_watch()
    S.phase = 'INIT'
    S.wrote_at = 0
    S.wrote_g = nil
    S.wrote_r = nil
    S.retrigger_fired = 0
    S.ident_seen_at = 0
    SEEN['ALREADY'] = nil
end

-- --------------------------------------------------------------------------------------------
-- re-resolution trigger. v1 default: NEVER (natural re-init only). Under the r146 law a UFunction
-- call from Lua is exactly the ScriptCall class that died on the GT; whether a Lua-THREAD
-- ProcessEvent call is survivable is UNTESTED - which is why CONFIG.ALLOW_RETRIGGER_CONSOLE
-- defaults false and v2 must re-qualify this before use (VERSIONS.md v2a).
-- --------------------------------------------------------------------------------------------
local function do_retrigger(comp, why)
    if not CONFIG.ALLOW_RETRIGGER_CONSOLE then
        print(P .. 'S5 RE-RESOLVE REFUSED - OnRep_SharedAppearanceInfo() is a UFunction/ScriptCall;'
            .. ' r146 fork law keeps it un-armed (CONFIG.ALLOW_RETRIGGER_CONSOLE, see VERSIONS.md v2a re-qualification)')
        return
    end
    S.retrigger_fired = S.retrigger_fired + 1
    print(P .. 'S5 RE-RESOLVE #' .. tostring(S.retrigger_fired) .. ' calling CharacterAppearanceComponent:OnRep_SharedAppearanceInfo() (' .. why .. ')')
    local ok, err = pcall(function() return comp:OnRep_SharedAppearanceInfo() end)
    if not ok then
        err1('retrigger', err)
        print(P .. 'S5 RE-RESOLVE call FAILED (see ERR) - v2 must find another mechanism (VERSIONS.md)')
    else
        print(P .. 'S5 RE-RESOLVE returned OK - watch continues (rga change within a few ticks = this mechanism works)')
    end
end

-- --------------------------------------------------------------------------------------------
-- the async (Lua-thread) worker - same state machine v1 ran "on GT"; only the thread and the
-- resolution primitives changed (r146)
-- --------------------------------------------------------------------------------------------
local function worker_body(t)
    if t < S.release_t + CONFIG.WORKER_START_DELAY_S then return end
    S.worker_ticks = S.worker_ticks + 1
    if not S.worker_started then
        S.worker_started = true
        print(P .. 'S3 WORKER live (first tick at +' .. (t - LOAD_T) .. 's, LUA THREAD per r146 law)')
    end

    local okp = ensure_props()

    -- drain component-birth queue (NotifyOnNewObject inserts are plain table ops; names resolved
    -- here with the proven GetOuter/GetFName primitives only)
    while #S.births > 0 and S.births_logged < 64 do
        local o = table.remove(S.births, 1)
        S.births_logged = S.births_logged + 1
        if #S.seen_comps < 32 then S.seen_comps[#S.seen_comps + 1] = o end
        local outer = nil
        pcall(function() outer = o:GetOuter() end)
        print(P .. 'S2 BIRTH CharacterAppearanceComponent constructed: ' .. oname(o) .. ' outer=' .. oname(outer))
    end

    if not okp then
        say('NOPROPS', P .. 'S4 ABORT custom-property registration failed (see STEP RCP FAIL lines)')
        return
    end

    local pawn, comp, why = find_local_pair()
    if pawn == nil then
        say_every('NOPAWN', 30, P .. 'S3 IDLE no local pawn comp yet (' .. tostring(why) .. ') os=' .. t)
        return
    end

    local bci, bci_src = first_non_nil(pawn, { 'CharacterInformationComponent', 'BaseCharacterInfo' })
    if bci == nil then
        say_every('BCIFAIL', 30, P .. 'S3 RESOLVE FAIL pawn=' .. oname(pawn) .. ' bci=false (tried CharacterInformationComponent, BaseCharacterInfo) - see ERR lines for name drift')
        return
    end

    local comp_key = oname(comp)
    if comp_key ~= S.comp_key then
        S.pawn, S.comp, S.bci = pawn, comp, bci
        S.pawn_key, S.comp_key, S.bci_key = oname(pawn), comp_key, oname(bci)
        reset_watch()
        print(P .. 'S3 component identity (' .. comp_key .. ') - (re)arming state machine')
        on_first_resolve(pawn, comp, bci)
    end

    -- identity from the replicated BCI (property-name access = layout-version-robust; proven read
    -- primitive class - Ord4 pi.Race/pi.Gender on the Lua thread)
    local r = bnum(try_prop(bci, 'Race'))
    local g = bnum(try_prop(bci, 'Gender'))
    if S.force_race ~= nil then r = S.force_race end
    if S.force_gender ~= nil then g = S.force_gender end

    if r == nil or g == nil or r < 0 or r > 8 or g < 0 or g > 1 then
        say_every('IDENTBAD', 30, P .. 'S5 IDENTITY out of range race=' .. tostring(r) .. ' gender=' .. tostring(g) .. ' - refusing to write')
        return
    end

    if r == 0 and g == 0 then
        -- Kaelar/Male default: EITHER genuinely Kaelar-male, OR the replicated identity has not
        -- landed yet (server gates: AOC_BCI_IDENTITY, default ON since r140). NEVER write 0/0 over
        -- a possibly-live mirror: the resolver already defaults to cell0 anyway.
        say_every('IDENT00', 30, P .. 'S5 WAIT-IDENTITY BCI=0/0 (Kaelar/Male or not-yet-replicated) - no write; heartbeat continues')
        return
    end

    if S.ident_seen_at == 0 then
        S.ident_seen_at = t
        print(P .. 'S5 IDENTITY race=' .. race_label(r) .. ' gender=' .. gender_label(g)
            .. ' intended=' .. expected_label(g, r) .. (S.force_race ~= nil and ' [FORCED]' or '') .. ' os=' .. t)
    end

    local cur_g, cur_r, cur_ctx = mirror_get(comp)
    if cur_g == nil or cur_r == nil then
        err1('mirrorread', 'mirror custom-property read returned nil - register/readback failed')
        print(P .. 'S4 ABORT cannot read mirror custom properties (ByteProperty support?) - boot falsifier hit, report this line')
        return
    end

    if cur_g ~= g or cur_r ~= r then
        -- capture apply-detection baseline right before the FIRST write for this component
        if S.wrote_at == 0 then
            local rga = read_id_struct(comp, 'RaceGenderAppearanceId')
            S.base_rga_name = rga and rga.name or '?'
            S.base_rga_guid = rga and rga.guid or '?'
            S.base_skel = skeleton_name(comp)
        end
        local wok = mirror_set(comp, g, r)
        local vg, vr, vctx = mirror_get(comp)
        print(P .. 'S4 WRITE gender=' .. tostring(g) .. ' race=' .. tostring(r)
            .. ' set_ok=' .. tostring(wok) .. ' readback g=' .. tostring(vg) .. ' r=' .. tostring(vr)
            .. ' ctx&0xFF=' .. tostring(vctx) .. ' os=' .. t)
        if vg == g and vr == r then
            S.phase = 'WRITTEN_WATCH'
            S.wrote_at = t
            S.wrote_g, S.wrote_r = g, r
            print(P .. 'S4 VERIFY OK - mirror now ' .. expected_label(g, r)
                .. '; waiting for a NATURAL AsyncInit re-resolution (r130 R3: ~3x/session). WATCH_S=' .. CONFIG.WATCH_S)
        else
            S.phase = 'WRITE-FAIL'
            print(P .. 'VERDICT WRITE-FAIL readback mismatch - custom-prop WRITE semantics broken on this fork (VERSIONS.md v1.1.1 contingency: packed IntProperty write)')
        end
    else
        say('ALREADY', P .. 'S4 SKIP mirror already matches intent ' .. expected_label(g, r) .. ' (idempotent)')
    end

    -- ---- watch for application (natural re-init flips the reflected rga + skeleton) ----
    if S.phase == 'WRITTEN_WATCH' then
        if CONFIG.AUTO_RETRIGGER and S.retrigger_fired == 0 and (t - S.wrote_at) >= CONFIG.RETRIGGER_AFTER_S then
            do_retrigger(comp, 'auto: AUTO_RETRIGGER after ' .. CONFIG.RETRIGGER_AFTER_S .. 's - v2 mode')
        end

        local rga = read_id_struct(comp, 'RaceGenderAppearanceId')
        local nm, gu = (rga and rga.name) or '?', (rga and rga.guid) or '?'
        if (S.base_rga_guid ~= '?' and gu ~= S.base_rga_guid) or (S.base_rga_name ~= '?' and nm ~= S.base_rga_name) then
            S.phase = 'APPLIED'
            local oracle = ORACLE[gu and gu:upper() or '']
            local how = (S.retrigger_fired > 0) and 'after explicit re-trigger' or 'NATURAL re-init (no re-trigger used)'
            print(P .. 'S5 APPLIED rga ' .. S.base_rga_name .. '/' .. S.base_rga_guid .. ' -> ' .. nm .. '/' .. gu
                .. ' oracle=' .. tostring(oracle) .. ' skeleton=' .. skeleton_name(comp) .. ' (' .. how .. ')')
            print(P .. 'VERDICT PASS ' .. expected_label(g, r) .. ' resolved via ' .. how
                .. ' - HUMAN EYES: body should now render ' .. (RACE_NAMES[r + 1] or '?') .. '/' .. (GENDER_NAMES[g + 1] or '?') .. '. Oracle-extend candidate: '
                .. tostring(gu) .. '=' .. nm)
            S.verdicts = S.verdicts + 1
        elseif (t - S.wrote_at) > CONFIG.WATCH_S then
            S.phase = 'DEADLINE'
            print(P .. 'VERDICT WRITTEN-NOT-APPLIED mirror held ' .. expected_label(g, r) .. ' for ' .. CONFIG.WATCH_S
                .. 's but rga stayed ' .. S.base_rga_name .. '/' .. S.base_rga_guid
                .. ' - NO natural AsyncInit re-fire landed after the write. Next: VERSIONS.md v2 (re-qualified re-trigger).')
            S.verdicts = S.verdicts + 1
        end
    end

    if (S.worker_ticks % CONFIG.HEARTBEAT_TICKS) == 0 then
        local rga = read_id_struct(comp, 'RaceGenderAppearanceId')
        print(string.format('%sHEARTBEAT phase=%s mirror=%s/%s rga=%s/%s ident=%s/%s worker_ticks=%d +%ds',
            P, S.phase, tostring(cur_g), tostring(cur_r),
            (rga and rga.name) or '?', (rga and rga.guid) or '?',
            race_label(r), gender_label(g), S.worker_ticks, t - LOAD_T))
    end
end

-- --------------------------------------------------------------------------------------------
-- the ONE LoopAsync cadence (r146): sentinel (count-only) until released, then the worker.
-- Everything here runs on the async Lua thread - the only thread ever proven to survive object
-- work on this fork (Ord4, Nov 2026; BodySync S1 across 3 boots).
-- --------------------------------------------------------------------------------------------
local function loop_tick()
    S.async_ticks = S.async_ticks + 1
    local t = os.time()

    if not CONFIG.ENABLED then return false end

    if not S.released then
        if t < LOAD_T + CONFIG.WARMUP_S then
            say('WARM', P .. 'S1 warming up (R111K +30s gate; async Lua-thread cadence; gt_loop disabled per r146 law)')
            return false
        end
        local ok, comps = pcall(FindAllOf, 'CharacterAppearanceComponent')
        if (not ok) or comps == nil then
            S.stable = 0
            return false
        end
        if #comps >= 1 then S.stable = S.stable + 1 else S.stable = 0 end
        print(string.format(P .. 'S1 SENTINEL comps=%d stable=%d +%ds', #comps, S.stable, t - LOAD_T))
        if S.stable >= CONFIG.STABLE_TICKS then
            S.released = true
            S.release_t = t
            print(P .. 'S1 RELEASED ASYNC WORKER (acts from +' .. (CONFIG.WARMUP_S + CONFIG.STABLE_TICKS + CONFIG.WORKER_START_DELAY_S)
                .. 's; Lua thread - HookEngineTick must be 0 on this fork, r146 law)')
        end
        return false
    end

    -- async liveness: this same loop proves the loop is alive; the flag proves the worker body
    -- passed its start gate. If it never starts, say so (no more HookEngineTick=1 advice - that
    -- advice is what armed the r146 AV).
    if not S.worker_started and (t - S.release_t) > 120 then
        say_every('WORKERSILENT', 60, P .. 'S3 WORKER SILENT >120s after release - loop is alive (this line) but the worker body never ran; check no early exception above. NOTE (r146 law): HookEngineTick MUST be 0 - setting it to 1 arms UE4SS Lua-on-GT = deterministic AV.')
    end

    worker_body(t)
    return false
end

local function guard(fn)
    return function()
        local ok, err = pcall(fn)
        if not ok then print(P .. 'ERROR in loop body: ' .. tostring(err)) end
        return false
    end
end

-- --------------------------------------------------------------------------------------------
-- console command: `bodysync status|rewrite|setrace <n>|setgender <n>|help`
-- ('retrigger' exists but is refused while ALLOW_RETRIGGER_CONSOLE=false - r146 ScriptCall law)
-- --------------------------------------------------------------------------------------------
local function register_console()
    if type(RegisterConsoleCommandHandler) ~= 'function' then
        err1('console', 'RegisterConsoleCommandHandler missing')
        return false
    end
    local ok, err = pcall(RegisterConsoleCommandHandler, 'bodysync', function(full, params, out)
        local sub = (params and params[1]) or 'status'
        local function reply(s) print(P .. 'CMD ' .. s); if out ~= nil then pcall(function() out:Log(P .. s) end) end end
        if sub == 'help' then
            reply('status|rewrite|setrace <0..8>|setgender <0..1>|clear|retrigger(refused until v2-qualified)  - see ClientMods/BodySync/README.md')
        elseif sub == 'status' then
            if S.comp == nil then
                reply('no component resolved yet (phase=' .. S.phase .. ', released=' .. tostring(S.released) .. ', worker_ticks=' .. S.worker_ticks .. ')')
            else
                local g, r, ctx = mirror_get(S.comp)
                local rga = read_id_struct(S.comp, 'RaceGenderAppearanceId')
                reply(string.format('phase=%s mirror g=%s r=%s ctx=%s rga=%s/%s force=%s/%s retriggers=%d',
                    S.phase, tostring(g), tostring(r), tostring(ctx), (rga and rga.name) or '?', (rga and rga.guid) or '?',
                    tostring(S.force_race), tostring(S.force_gender), S.retrigger_fired))
            end
        elseif sub == 'retrigger' then
            if S.comp == nil then reply('no component yet') else do_retrigger(S.comp, 'manual: console') end
        elseif sub == 'rewrite' then
            S.wrote_at = 0
            SEEN['ALREADY'] = nil
            reply('re-arm requested - next worker tick re-checks identity vs mirror')
        elseif sub == 'setrace' then
            local n = params and tonumber(params[2])
            if n == nil or n < 0 or n > 8 then reply('setrace needs 0..8') else S.force_race = n; reply('force race := ' .. race_label(n) .. ' (use `clear` to restore BCI)') end
        elseif sub == 'setgender' then
            local n = params and tonumber(params[2])
            if n == nil or n < 0 or n > 1 then reply('setgender needs 0..1') else S.force_gender = n; reply('force gender := ' .. gender_label(n)) end
        elseif sub == 'clear' then
            S.force_race, S.force_gender = CONFIG.FORCE_RACE, CONFIG.FORCE_GENDER
            reply('force overrides cleared')
        else
            reply('unknown subcommand `' .. tostring(sub) .. '` - try `bodysync help`')
        end
        return true
    end)
    if not ok then err1('console:register', err) end
    return ok
end

-- --------------------------------------------------------------------------------------------
-- S0 - load-time (no UE object access here; only registrations)
-- --------------------------------------------------------------------------------------------
local function s0_probe()
    local names = { 'LoopAsync', 'LoopInGameThreadWithDelay', 'RegisterCustomProperty', 'RegisterConsoleCommandHandler',
                    'NotifyOnNewObject', 'StaticFindObject', 'FindAllOf', 'ExecuteInGameThread' }
    local parts = {}
    for _, n in ipairs(names) do
        parts[#parts + 1] = n .. '=' .. type(_G[n])
    end
    print(P .. 'S0 API: ' .. table.concat(parts, ' '))
    local okU, u2f = pcall(function() return type(UE and UE.NativeFunction) end)
    local okU2, u3f = pcall(function() return type(UE and UE.RemoteFunction) end)
    print(P .. 'S0 API(v2-probe): UE.NativeFunction=' .. tostring(okU and u2f or 'ERR')
        .. ' UE.RemoteFunction=' .. tostring(okU2 and u3f or 'ERR') .. ' (v2 hook/call path availability, VERSIONS.md - r146 law applies to BOTH)')
    print(P .. 'S0 PropertyTypes=' .. tostring(type(PropertyTypes)) .. ' ByteProperty='
        .. tostring(type(PropertyTypes) == 'table' and PropertyTypes.ByteProperty ~= nil))
end

if not CONFIG.ENABLED then
    print(P .. VERSION .. ' DISABLED via CONFIG.ENABLED=false - no registrations, total no-op')
    return
end

print(P .. VERSION .. ' LOADED (client body-mirror fixer, ASYNC LUA-THREAD per r146 fork law). Physics+run card: ClientMods/BodySync/README.md')
s0_probe()

register_console()

-- component-birth watcher: RECORD ONLY (plain table insert + print; the callback thread is
-- whatever runs StaticConstructObject - object touches happen later on the async worker).
if type(NotifyOnNewObject) == 'function' then
    local ok, err = pcall(NotifyOnNewObject, COMP_CLASS_PATH, function(obj)
        if #S.births < 64 then S.births[#S.births + 1] = obj end
        return false
    end)
    if not ok then err1('NotifyOnNewObject', err) end
end

local a_ok = false
if type(LoopAsync) == 'function' then
    a_ok = pcall(function() LoopAsync(CONFIG.LOOP_MS, guard(loop_tick)) end)
end

-- FORK LAW (r146): DO NOT ARM. LoopInGameThreadWithDelay executes Lua ON THE GAME THREAD; its
-- first object tick AV'd inside UE4SS.dll+0xB0A64A (READ null+0xC) on 2026-12-21 with
-- HookEngineTick=1. R111K (UE4SS+0xB0C10E, 2026-12-01) is the same subsystem; the standing fix is
-- the LIVE ini HookEngineTick = 0. Full forensics: Debugging/bodysync_gt_av_r146.md.
local g_ok = 'not-registered(r146)'
if CONFIG.USE_GT_WORKER and type(LoopInGameThreadWithDelay) == 'function' then
    print(P .. 'WARNING: CONFIG.USE_GT_WORKER=true - THIS REQUIRES HookEngineTick=1 WHICH IS THE r146 KILLER MECHANISM. Re-reading Debugging/bodysync_gt_av_r146.md before proceeding is mandatory.')
    g_ok = pcall(function() LoopInGameThreadWithDelay(CONFIG.LOOP_MS, guard(function()
        if S.released then worker_body(os.time()) end
        return false
    end)) end)
end

print(P .. 'S0 REGISTRY async_worker_loop=' .. tostring(a_ok) .. ' gt_loop=' .. tostring(g_ok)
    .. ' HookEngineTick_MUST_BE_0=true (r146 law)')
