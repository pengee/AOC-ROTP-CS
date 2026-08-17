-- dump_replayout.lua  (UE4SS Lua)
-- ============================================================================
-- Dumps the AUTHORITATIVE wire-handle (RepIndex) map for the local player's
-- pawn / PlayerController / PlayerState by reading UClass::ClassReps.
--
-- ClassReps is the canonical source for UE5 replication wire handles: it is the
-- full inherited + own property list, flattened, in the exact order UE5 assigns
-- RepLayout handles. This is what the client builds at runtime, so it is the
-- ground truth for emitting post-V3 property bunches.
--
-- Output:  <OUT_DIR>/pawn_repindex_map.json  (+ pc_ / playerstate_ when run)
--          Format matches Debugging/*_repindex_map.json consumed by
--          tools/SchemaGenerator/generate_schema.py.
--
-- USAGE:
--   1. Drop this file into your UE4SS Mods/<Mod>/Scripts/ folder (or run via
--      the UE4SS console: `lua require('dump_replayout')`).
--   2. Edit PAWN_CLASS_PATH below to the real APlayerPawn_C object path in AOC.
--      (Find it with `obj list class=BlueprintGeneratedClass` or grep the
--      AssetRegistry for "PlayerPawn".)
--   3. The script prints the map to the UE4SS log AND writes the JSON next to
--      the other repindex maps.
--
-- If ClassReps is not directly accessible in your UE4SS build, see the
-- FALLBACK note at the bottom — it reads the same data via the live pawn's
-- ActorChannel replicator.
-- ============================================================================

local OUT_DIR = "D:/DEV/AOC/AOC-ROTP-CS/Debugging"

-- >>> EDIT THIS to the real object path of the local player pawn class. <<<
-- Typical UE5 BP-generated class path shape:
local PAWN_CLASS_PATH   = "/Game/Characters/Player/PlayerPawn.PlayerPawn_C"
local PC_CLASS_PATH     = "/Game/.../AoCPlayerController.AoCPlayerController_C"   -- optional
local PS_CLASS_PATH     = "/Game/.../AoCPlayerState.AoCPlayerState_C"             -- optional

local TARGETS = {
    { label = "pawn",            path = PAWN_CLASS_PATH },
    { label = "pc",              path = PC_CLASS_PATH },
    { label = "playerstate",     path = PS_CLASS_PATH },
}

-------------------------------------------------------------------------------
-- Helpers
-------------------------------------------------------------------------------

local function safe_name(prop)
    -- FProperty::GetName() in UE4SS Lua is usually `prop:GetName()`.
    local ok, n = pcall(function() return prop:GetName() end)
    if ok and n then return n end
    -- Fallback: some builds expose the name through GetFName()->GetDisplayText.
    local ok2, m = pcall(function() return prop:GetFName():GetDisplayText() end)
    if ok2 and m then return m end
    return "?"
end

local function safe_type(prop)
    local ok, t = pcall(function() return prop:GetCPPType() end)
    if ok and t then return t end
    return ""
end

-- Write a repindex map in the same schema as the existing IDA-derived files.
local function write_map(label, uclass, props)
    local out = {
        class = label,
        method = "UClass::ClassReps (live client, UE4SS)",
        array_ea = "0x0", -- not meaningful for a live dump; kept for schema parity
        count = #props,
        properties = props,
    }
    local path = OUT_DIR .. "/" .. label .. "_repindex_map.json"
    local f = io.open(path, "w")
    if not f then
        print("[dump] WARN: could not open " .. path .. " for writing")
        return
    end
    f:write("{\n")
    f:write('  "class": ' .. string.format("%q", label) .. ",\n")
    f:write('  "method": "UClass::ClassReps (live client, UE4SS)",\n')
    f:write('  "array_ea": "0x0",\n')
    f:write('  "count": ' .. #props .. ",\n")
    f:write('  "properties": [\n')
    for i, p in ipairs(props) do
        f:write("    { \"rep_index\": " .. p.rep_index
            .. ", \"name\": " .. string.format("%q", p.name)
            .. ", \"struct_ea\": " .. string.format("%q", p.struct_ea)
            .. (p.type and (', "type": ' .. string.format("%q", p.type)) or "")
            .. " }" .. (i < #props and "," or "") .. "\n")
    end
    f:write("  ]\n}\n")
    f:close()
    print("[dump] wrote " .. path .. " (" .. #props .. " props)")
end

-------------------------------------------------------------------------------
-- Core: dump ClassReps for one UClass
-------------------------------------------------------------------------------

local function dump_class(label, uclass)
    if not uclass then
        print("[dump] " .. label .. ": class not found, skipping")
        return
    end
    print("\n[dump] === " .. label .. " (" .. tostring(uclass:GetName()) .. ") ===")

    -- ClassReps is a TArray<FRepRecord>. Each FRepRecord has:
    --   FProperty* Property  (offset 0)
    --   int32      Index      (the RepLayout wire handle; offset 8 on 64-bit)
    --   uint32     ...condition flags...
    local reps = uclass.ClassReps
    local props = {}
    if reps then
        local n = reps:Num and reps:Num() or (#reps)
        for i = 0, n - 1 do
            local rec = reps[i]
            if rec then
                local prop = rec.Property
                local idx  = rec.Index or i
                table.insert(props, {
                    rep_index = idx,
                    name = safe_name(prop),
                    struct_ea = "0x" .. string.format("%x", tonumber(tostring(prop)) or 0),
                    type = safe_type(prop),
                })
            end
        end
    end

    if #props == 0 then
        print("[dump] " .. label .. ": ClassReps empty or not accessible via this API.")
        print("[dump]        -> try the FALLBACK (ActorChannel replicator) below,")
        print("[dump]           or edit PAWN_CLASS_PATH / adjust the member access.")
        return
    end

    -- Print to log
    for _, p in ipairs(props) do
        print(string.format("  [%3d] %s  %s", p.rep_index, p.name, p.type or ""))
    end
    write_map(label, uclass, props)
end

-------------------------------------------------------------------------------
-- Main
-------------------------------------------------------------------------------

print("[dump] AOC RepLayout dumper starting...")

for _, t in ipairs(TARGETS) do
    local uclass = nil
    local ok, obj = pcall(function() return FindObject(t.path) end)
    if ok and obj then
        uclass = obj
    else
        -- BlueprintGeneratedClass may need the _C suffix resolved differently.
        print("[dump] FindObject('" .. t.path .. "') failed: " .. tostring(obj))
    end
    dump_class(t.label, uclass)
end

print("[dump] done. pawn_repindex_map.json (if produced) feeds generate_schema.py.")

-- ============================================================================
-- FALLBACK (if ClassReps is nil above):
--   Walk a LIVE replicated actor's ActorChannel -> FObjectReplicator ->
--   FRepLayout::Cmds. Cmds[] is the authoritative flattened handle list with
--   per-command BitSize. In UE4SS Lua you can reach it once the pawn exists:
--
--     local pawn = UE.GetPlayerPawn(0)            -- or your engine accessor
--     local chan = pawn:GetNetConnection():GetActorChannel(pawn)
--     local repl = chan.ActorReplicator            -- FObjectReplicator*
--     local rl   = repl.RepLayout                 -- FRepLayout*
--     for i, cmd in ipairs(rl.Cmds) do
--        print(i, cmd.Type, cmd.Name, cmd.NumBits)
--     end
--
--   Adjust member names to your UE4SS build; the principle (Cmds[] order ==
--   wire handle order, with NumBits per command) is what we need.
-- ============================================================================
