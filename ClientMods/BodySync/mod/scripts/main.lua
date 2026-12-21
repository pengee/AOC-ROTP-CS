--[[
BodySync v1.0.0 (2026-12-20) - CLIENT-SIDE body-mirror fixer for the AOC-ROTP emulator.
Complement to the r131 server-side closure (Debugging/ord4_reader_runbook.md "r131 RUN VERDICT"):
non-Kaelar world bodies are unreachable from server-emitted DATA (every shipped SAII row's cell0 is
KaeM); the ONLY client-legal resolver, UBaseModularAppearanceComponent::AsyncInitSharedAppearanceInfo
(sub_5FFECF0), reads the NON-replicated mirror bytes comp+0x782 (Gender) / comp+0x783 (Race) whose
setters are server-family-gated (sub_56F0EC0, final since r129b). This mod writes those two bytes
directly from the ALREADY-REPLICATED BCI identity (UCharacterInfo.Race/Gender, Net+RepNotify, landed
live r129b/r139) and then watches for a NATURAL AsyncInit re-fire (3x/session, r130 R3) to apply.

Physics + citations: ClientMods/BodySync/README.md. Iteration ladder: VERSIONS.md.

ARCHITECTURE = the R111K i6 / R123BodyProbe proven template for THIS fork (do not re-derive):
  * LoopAsync (Lua thread) = COUNT-ONLY FindAllOf sentinel; NO property/method access there (i4/i5).
  * LoopInGameThreadWithDelay = the only thread that touches objects; requires [Hooks] HookEngineTick=1.
  * Never touch objects before LOAD+30s (i3 AV law). Everything pcall'd, error text printed once.
  * Nothing runs during world load; state machine is idempotent and self-healing (re-checks mirror vs
    intended every GT poll; rewrite only on mismatch; never acts while identity is default 0/0).

v1 is deliberately CONSERVATIVE: mirror write + PASSIVE observation of natural re-resolution.
The explicit re-trigger (OnRep_SharedAppearanceInfo) is OFF by default (CONFIG.AUTO_RETRIGGER=false)
and only fires via the in-game console command `bodysync retrigger` - one boot then cleanly answers
"did a natural re-init come after our write?" If the game console is unavailable, flip
AUTO_RETRIGGER=true in this file for the next boot (that IS v2; see VERSIONS.md).

Rollback: delete the BodySync mod folder (or uninstall.ps1). Zero persistent state: the mod only
mutates two in-memory bytes on the LOCAL player's pawn appearance component.
]]

local VERSION = 'v1.0.0'
local P = '[BodySync] '
local LOAD_T = os.time()

-- ============================ CONFIG (edit freely, hot-reloadable) ============================
local CONFIG = {
    ENABLED          = true,   -- master toggle; false = S0 line then total silence
    FORCE_RACE       = nil,    -- A/B override: 0..8 (ECharacterRace) - nil = use replicated BCI
    FORCE_GENDER     = nil,    -- A/B override: 0..1 (ECharacterGender)
    WARMUP_S         = 30,     -- R111K law: no object work before load + this
    STABLE_TICKS     = 5,      -- sentinel: appearance-component count >=1 held this many 1s ticks
    GT_START_DELAY_S = 10,     -- R123 law: GT worker idles this long after sentinel release
    GT_POLL_MS       = 2000,   -- GT cadence
    WATCH_S          = 240,    -- post-write window waiting for a NATURAL re-resolution
    AUTO_RETRIGGER   = false,  -- v1 default: natural re-init ONLY (v2 flips this, see VERSIONS.md)
    RETRIGGER_AFTER_S= 45,     -- v2: seconds after write before auto OnRep re-trigger fires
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
local CUSTOM_PROP_CLASSES = {
    COMP_CLASS_PATH,
    '/Script/GameSystemsPlugin.BaseModularAppearanceComponent', -- belt-and-braces if IsA() vs exact-class semantics differ
}

-- --------------------------------------------------------------------------------------------
-- tiny helpers (patterns lifted from Ord4ReaderMod v5.3 / R123BodyProbe v1.0 / R111K i6)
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

local function fstr(f)
    local ok, s = pcall(function() return f:ToString() end)
    if ok and type(s) == 'string' then return s end
    return '?'
end

local function opath(o)
    if o == nil then return 'nil' end
    local ok, s = pcall(function() return o:GetPathName() end)
    if ok and type(s) == 'string' then return s end
    return '?'
end

local function oclass(o)
    if o == nil then return 'nil' end
    local ok, s = pcall(function() return o:GetClass():GetName() end)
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

-- struct-with-Name/Guid readers (FAppearanceInfoId / FRaceGenderAppearanceId shapes; Ord4 read_doid pattern)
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
    local ok, s = pcall(function() return sk:GetFName():ToString() end)
    return (ok and s) or '?'
end

-- --------------------------------------------------------------------------------------------
-- state
-- --------------------------------------------------------------------------------------------
local S = {
    released = false, release_t = 0, stable = 0, async_ticks = 0, gt_ticks = 0,
    props_state = 'untried',        -- untried | ok | failed
    births = {}, births_logged = 0,
    pc = nil, pawn = nil, comp = nil, bci = nil,
    comp_key = '', bci_key = '',
    phase = 'INIT',                 -- INIT | IDLE | WAIT_IDENTITY | MONITOR | WRITTEN_WATCH | APPLIED | DEADLINE
    base_rga_name = '', base_rga_guid = '', base_skel = '', base_ctx = nil,
    wrote_at = 0, wrote_g = nil, wrote_r = nil,
    retrigger_fired = 0, retrigger_requested = false,
    ident_seen_at = 0, verdicts = 0,
    force_race = CONFIG.FORCE_RACE, force_gender = CONFIG.FORCE_GENDER,
}

-- --------------------------------------------------------------------------------------------
-- custom properties for the two non-reflected mirror bytes (+ read-only context dword)
-- RegisterCustomProperty = docs-verified (Docs/lua-api/global-functions/registercustomproperty.md,
-- PropertyTypes.ByteProperty). Lua-side __index/__newindex only - no game-visible reflection change.
-- --------------------------------------------------------------------------------------------
local function ensure_props()
    if S.props_state ~= 'untried' then return S.props_state == 'ok' end
    S.props_state = 'ok'
    local defs = {
        { name = 'BodySyncGender', typ = PropertyTypes.ByteProperty, off = CONFIG.MIRROR_GENDER },
        { name = 'BodySyncRace',   typ = PropertyTypes.ByteProperty, off = CONFIG.MIRROR_RACE },
        { name = 'BodySyncCtx',    typ = PropertyTypes.IntProperty,  off = CONFIG.MIRROR_CTX },
    }
    for _, cls in ipairs(CUSTOM_PROP_CLASSES) do
        for _, d in ipairs(defs) do
            local ok, err = pcall(RegisterCustomProperty, {
                ['Name'] = d.name,
                ['Type'] = d.typ,
                ['BelongsToClass'] = cls,
                ['OffsetInternal'] = d.off,
            })
            if not ok then
                -- second registration of the same name (hot reload / base-class collision) is fine;
                -- the functional arbiter is the S4 VERIFY readback, not this line.
                err1('reg:' .. d.name .. '@' .. cls, err)
            end
        end
    end
    print(P .. 'S3 custom props registered: BodySyncGender@0x' .. string.format('%X', CONFIG.MIRROR_GENDER)
        .. ' BodySyncRace@0x' .. string.format('%X', CONFIG.MIRROR_RACE)
        .. ' BodySyncCtx@0x' .. string.format('%X', CONFIG.MIRROR_CTX) .. ' (ByteProperty x2 + IntProperty ctx)')
    return true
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
-- resolution: world -> local PC -> pawn -> BCI + appearance component (R123-proven accessors)
-- --------------------------------------------------------------------------------------------
local MENU_CLASS_HINTS = { 'reator', 'ogin', 'obby', 'review', 'pectat' } -- CharacterCreation/Login/Lobby/Preview/Spectator

local function is_menu_controller(cname)
    if cname == nil then return false end
    for _, h in ipairs(MENU_CLASS_HINTS) do
        if string.find(cname, h, 1, true) then return true end
    end
    return false
end

local function find_local_pawn()
    local comps = nil
    local ok, r = pcall(FindAllOf, 'CharacterAppearanceComponent')
    if ok then comps = r end
    if comps == nil or #comps == 0 then return nil, nil, nil, 'no appearance components yet' end
    local tried = {}
    for i = 1, math.min(#comps, 16) do
        local w = nil
        pcall(function() w = comps[i]:GetWorld() end)
        if w ~= nil then
            local wkey = opath(w)
            if not tried[wkey] then
                tried[wkey] = true
                local pc = nil
                local ok2, e2 = pcall(function()
                    local gs = StaticFindObject('/Script/Engine.GameplayStatics')
                    if gs == nil then return nil end
                    return gs:GetPlayerController(w, 0)
                end)
                if not ok2 then err1('GetPlayerController', e2) end
                if pc ~= nil then
                    local pawn = try_prop(pc, 'Pawn')
                    if pawn ~= nil then
                        return pc, pawn, w, nil
                    end
                end
            end
        end
    end
    return nil, nil, nil, 'no PC.Pawn in any candidate world'
end

local function on_first_resolve(pawn, comp, bci)
    local saii = read_id_struct(comp, 'SharedAppearanceInfoId')
    local rga = read_id_struct(comp, 'RaceGenderAppearanceId')
    local g, r, ctx = mirror_get(comp)
    print(P .. 'S3 RESOLVE pawn=' .. opath(pawn) .. '[' .. oclass(pawn) .. ']'
        .. ' comp=' .. opath(comp) .. '[' .. oclass(comp) .. ']'
        .. ' bci=' .. opath(bci) .. '[' .. oclass(bci) .. ']')
    print(P .. 'S3 STATE saii=' .. (saii and (saii.guid .. ' name=' .. saii.name) or '?')
        .. ' rga=' .. (rga and (rga.guid .. ' name=' .. rga.name) or '?')
        .. ' skeleton=' .. skeleton_name(comp))
    print(P .. 'S3 MIRROR raw: gender@0x782=' .. tostring(g) .. ' race@0x783=' .. tostring(r)
        .. ' ctx@0x784&0xFF=' .. tostring(ctx) .. ' (expect 0/0 + ctx 0x8 on an untouched pawn; r130 rawm decode)')
    if saii and saii.guid and saii.guid:upper() ~= '0x5429E4D51CE60000' then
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
-- re-resolution trigger (v1: manual only; v2 default-on candidate)
-- OnRep_SharedAppearanceInfo is a REFLECTED UFunction (SDK GameSystemsPlugin_classes.hpp:17764)
-- -> callable via UE4SS ProcessEvent marshalling (game thread), the safest available re-entry into
-- the AsyncInit path. UNVERIFIED whether it re-invokes AsyncInit - the rga watch decides.
-- --------------------------------------------------------------------------------------------
local function do_retrigger(comp, why)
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
-- the game-thread state machine
-- --------------------------------------------------------------------------------------------
local function gt_body()
    if not S.released then return false end
    local t = os.time()
    if t < S.release_t + CONFIG.GT_START_DELAY_S then return false end
    S.gt_ticks = S.gt_ticks + 1
    if S.gt_ticks == 1 then print(P .. 'S3 GT worker live (first tick at +' .. (t - LOAD_T) .. 's)') end

    -- drain component-birth queue recorded by NotifyOnNewObject (thread-safe: plain table inserts there)
    while #S.births > 0 and S.births_logged < 64 do
        local o = table.remove(S.births, 1)
        S.births_logged = S.births_logged + 1
        local outer = nil
        pcall(function() outer = o:GetOuter() end)
        print(P .. 'S2 BIRTH CharacterAppearanceComponent constructed: ' .. opath(o) .. ' outer=' .. opath(outer))
    end

    ensure_props()

    local pc, pawn, world, why = find_local_pawn()
    if pawn == nil then
        say_every('NOPAWN', 30, P .. 'S3 IDLE no local pawn yet (' .. tostring(why) .. ') os=' .. t)
        return false
    end
    local cname = oclass(pc)
    if is_menu_controller(cname) then
        say_every('MENU' .. cname, 30, P .. 'S3 IDLE menu/creator controller=' .. cname .. ' world=' .. opath(world) .. ' - no-op by design')
        return false
    end

    local bci, bci_src = first_non_nil(pawn, { 'CharacterInformationComponent', 'BaseCharacterInfo' })
    local comp, comp_src = first_non_nil(pawn, { 'CharacterAppearance', 'Character Appearance', 'AppearanceComponent' })
    if comp == nil or bci == nil then
        say_every('RESOLVEFAIL', 30, P .. 'S3 RESOLVE FAIL pawn=' .. opath(pawn) .. ' bci=' .. tostring(bci ~= nil)
            .. '(' .. tostring(bci_src) .. ' tried) comp=' .. tostring(comp ~= nil) .. '(' .. tostring(comp_src) .. ' tried) - see ERR lines for name drift')
        return false
    end

    local comp_key = opath(comp)
    if comp_key ~= S.comp_key then
        S.pc, S.pawn, S.comp, S.bci = pc, pawn, comp, bci
        S.comp_key, S.bci_key = comp_key, opath(bci)
        reset_watch()
        print(P .. 'S3 component identity (' .. comp_key .. ') - (re)arming state machine')
        on_first_resolve(pawn, comp, bci)
    end

    -- identity from the replicated BCI (property-name access = layout-version-robust)
    local r = bnum(try_prop(bci, 'Race'))
    local g = bnum(try_prop(bci, 'Gender'))
    if S.force_race ~= nil then r = S.force_race end
    if S.force_gender ~= nil then g = S.force_gender end

    if r == nil or g == nil or r < 0 or r > 8 or g < 0 or g > 1 then
        say_every('IDENTBAD', 30, P .. 'S5 IDENTITY out of range race=' .. tostring(r) .. ' gender=' .. tostring(g) .. ' - refusing to write')
        return false
    end

    if r == 0 and g == 0 then
        -- Kaelar/Male default: EITHER genuinely Kaelar-male, OR the replicated identity has not
        -- landed yet (server gates: AOC_BCI_IDENTITY, default ON since r140). NEVER write 0/0 over
        -- a possibly-live mirror: the resolver already defaults to cell0 anyway.
        say_every('IDENT00', 30, P .. 'S5 WAIT-IDENTITY BCI=0/0 (Kaelar/Male or not-yet-replicated) - no write; heartbeat continues')
        return false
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
        return false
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
            print(P .. 'VERDICT WRITE-FAIL readback mismatch - RegisterCustomProperty write semantics broken on this fork (VERSIONS.md v1.1 contingency: packed IntProperty write)')
        end
    else
        say('ALREADY', P .. 'S4 SKIP mirror already matches intent ' .. expected_label(g, r) .. ' (idempotent)')
    end

    -- ---- watch for application (natural re-init flips the reflected rga + skeleton) ----
    if S.phase == 'WRITTEN_WATCH' then
        if S.retrigger_requested then
            S.retrigger_requested = false
            do_retrigger(comp, 'manual: console `bodysync retrigger`')
        end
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
                .. ' - NO natural AsyncInit re-fire landed after the write. Next: `bodysync retrigger` (manual) then VERSIONS.md v2.')
            S.verdicts = S.verdicts + 1
        end
    end

    if (S.gt_ticks % 15) == 0 then
        local rga = read_id_struct(comp, 'RaceGenderAppearanceId')
        print(string.format('%sHEARTBEAT phase=%s mirror=%s/%s rga=%s/%s ident=%s/%s gt_ticks=%d +%ds',
            P, S.phase, tostring(cur_g), tostring(cur_r),
            (rga and rga.name) or '?', (rga and rga.guid) or '?',
            race_label(r), gender_label(g), S.gt_ticks, t - LOAD_T))
    end
    return false
end

-- --------------------------------------------------------------------------------------------
-- async sentinel (Lua thread; COUNT-ONLY - R111K i4/i5 law)
-- --------------------------------------------------------------------------------------------
local function sentinel()
    S.async_ticks = S.async_ticks + 1
    local t = os.time()
    if t < LOAD_T + CONFIG.WARMUP_S then
        say('WARM', P .. 'S1 warming up (R111K +30s gate; gt=' .. tostring(type(LoopInGameThreadWithDelay) == 'function') .. ')')
        return false
    end
    if S.released then
        -- GT liveness watchdog: sentinel runs on its own loop, safe to print
        if S.gt_ticks == 0 and (t - S.release_t) > 120 then
            say_every('GTSILENT', 60, P .. 'S3 GT WORKER SILENT >120s - set [Hooks] HookEngineTick=1 in ue4ss/UE4SS-settings.ini (prerequisite P3)')
        end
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
        print(P .. 'S1 RELEASED GT worker (acts from +' .. (CONFIG.WARMUP_S + CONFIG.STABLE_TICKS + CONFIG.GT_START_DELAY_S)
            .. 's; needs HookEngineTick=1) - no object writes on the Lua thread, ever')
    end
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
-- console command: `bodysync status|retrigger|rewrite|setrace <n>|setgender <n>|clear|help`
-- (RegisterConsoleCommandHandler - docs-verified; requires the game console to be reachable.
-- v1 does NOT depend on this - it is an in-boot A/B tool.)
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
            reply('status|retrigger|rewrite|setrace <0..8>|setgender <0..1>|clear  (see ClientMods/BodySync/README.md)')
        elseif sub == 'status' then
            if S.comp == nil then
                reply('no component resolved yet (phase=' .. S.phase .. ', released=' .. tostring(S.released) .. ', gt_ticks=' .. S.gt_ticks .. ')')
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
            reply('re-arm requested - next GT tick re-checks identity vs mirror')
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
    local api = {}
    for _, n in ipairs({ 'LoopAsync', 'LoopInGameThreadWithDelay', 'RegisterCustomProperty', 'RegisterConsoleCommandHandler',
                         'NotifyOnNewObject', 'StaticFindObject', 'FindAllOf', 'ExecuteInGameThread' }) do
        api[n] = type(_G[n])
    end
    local parts = {}
    for _, n in ipairs({ 'LoopAsync', 'LoopInGameThreadWithDelay', 'RegisterCustomProperty', 'RegisterConsoleCommandHandler',
                         'NotifyOnNewObject', 'StaticFindObject', 'FindAllOf', 'ExecuteInGameThread' }) do
        parts[#parts + 1] = n .. '=' .. api[n]
    end
    print(P .. 'S0 API: ' .. table.concat(parts, ' '))
    local okU, u2f = pcall(function() return type(UE and UE.NativeFunction) end)
    local okU2, u3f = pcall(function() return type(UE and UE.RemoteFunction) end)
    print(P .. 'S0 API(v2-probe): UE.NativeFunction=' .. tostring(okU and u2f or 'ERR')
        .. ' UE.RemoteFunction=' .. tostring(okU2 and u3f or 'ERR') .. ' (v2 hook/call path availability, VERSIONS.md)')
    print(P .. 'S0 PropertyTypes=' .. tostring(type(PropertyTypes)) .. ' ByteProperty='
        .. tostring(type(PropertyTypes) == 'table' and PropertyTypes.ByteProperty ~= nil))
end

if not CONFIG.ENABLED then
    print(P .. VERSION .. ' DISABLED via CONFIG.ENABLED=false - no registrations, total no-op')
    return
end

print(P .. VERSION .. ' LOADED (client body-mirror fixer; r131-closure complement). Physics+run card: ClientMods/BodySync/README.md')
s0_probe()

register_console()

-- component-birth watcher: RECORD ONLY (the callback thread is whatever runs StaticConstructObject -
-- never touch fields here beyond a table insert + plain print; names are logged on GT).
if type(NotifyOnNewObject) == 'function' then
    local ok, err = pcall(NotifyOnNewObject, COMP_CLASS_PATH, function(obj)
        if #S.births < 64 then S.births[#S.births + 1] = obj end
        return false
    end)
    if not ok then err1('NotifyOnNewObject', err) end
end

local a_ok = false
if type(LoopAsync) == 'function' then
    a_ok = pcall(function() LoopAsync(1000, guard(sentinel)) end)
end
local g_ok = false
if type(LoopInGameThreadWithDelay) == 'function' then
    g_ok = pcall(function() LoopInGameThreadWithDelay(CONFIG.GT_POLL_MS, guard(gt_body)) end)
end
print(P .. 'S0 REGISTRY async_sentinel=' .. tostring(a_ok) .. ' gt_worker=' .. tostring(g_ok)
    .. ' gt_requires_HookEngineTick=1')
