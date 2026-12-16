namespace Aoc.GameServer.World
{
    public enum AbilityIds : ulong
    {
        SprintStart = 0x0EF0111DF10F73BC,
        SprintEnd = 0x0000_0081_F10F_73BCUL,
        Dodge = 0x2EF0121DF10F73BC,
        QuickWit = 0x3EF01A9DF10F73BC,
        UnknownAbilityEnd = 0x0000_00FF_FFFF_FFFFUL,
    }

    /// <summary>The trigger-guid family label (pinned by AbilityLabelTests). The END
    /// family: the low 40 bits are constant (observed 0x10E3/0x06E3/0x05E3 high words);
    /// compare the MASKED guid against the MASKED pattern (the r36 bug compared
    /// masked-vs-full - always false, so every END printed "unknown family member").</summary>
    public static class Abilities
    {
        // r50: the END family needs the MASK compare (the r36 law - the high words vary
        // per ability; a plain enum cast only matches a guid whose high 24 bits are
        // zero, which none of the observed ENDs are). The labels carry the " (Name)"
        // form the detector log line embeds directly.
        private const ulong EndFamilyMask = 0x0000_00FF_FFFF_FFFFUL;

        public static string GetAbilityName(ulong abilityId)
        {
            // check if ability start
            string? name = Enum.GetName((AbilityIds) abilityId);

            // check if ability end
            if (string.IsNullOrEmpty(name))
            {
                name = Enum.GetName((AbilityIds) (abilityId & EndFamilyMask));
            }

            // check if client's FIRST activation
            if (string.IsNullOrEmpty(name))
            {
                // Ability carries a locally-PREDICTED guid = the confirmed guid minus
                // 0x2000_0100 (the Quick Wit pair: 0x3EF01A9D confirmed vs 0x1EF0199D
                // predicted - the first press always "unrecognized"). If [guid + 0x20000100]
                // names an ability, this IS that ability's predicted first press.
                if ((abilityId & 0xFFFFFFFFUL) == 0xF10F73BCUL)
                {
                    name = Enum.GetName((AbilityIds) (abilityId + (0x2000_0100UL << 32)));
                    
                    return string.IsNullOrEmpty(name)
                        ? " (an unrecognized ability instance - likely a first-press prediction)"
                        : $" ({name} - the client-predicted first press)";
                }
            }
            
            return !string.IsNullOrEmpty(name) ? $" ({name})" : " (Unknown Ability ID)";
        }

        // G2-3 r111j THE CANONICAL-GUID LAW (docs/archive/PLAN - Gameplay Reply ch77.md Q3). The
        // replicated Cooldowns array is keyed by the ability's CONFIRMED DESIGN guid (Quick Wit =
        // 0x3EF01A9DF10F73BC). A ServerTriggerAbility arrives as EITHER the design guid (every press
        // after the client has resolved it) OR the locally-PREDICTED first-press guid = design minus
        // 0x20000100<<32 (Quick Wit 0x1EF0199DF10F73BC). r111i blindly added the offset to whatever
        // arrived -> confirmed presses produced the phantom 0x5EF01B9D... which the client's
        // OnPostReplicatedCooldownAdd cannot resolve, so NO cooldown ever painted (bar returned to
        // usable instantly). Map BOTH forms to the canonical design guid; return false for anything
        // not in the bar-cooldown set so we never emit a bogus-keyed element.
        // Set = the bar spells with a server-authoritative cooldown; grow as design cooldown data
        // lands. Quick Wit only for now (the Q3 target; sprint/dodge are toggles/rolls, no bar sweep).
        private const ulong PredictionOffset = 0x2000_0100UL << 32;
        private static readonly ulong[] BarCooldownDesignGuids = { (ulong)AbilityIds.QuickWit };

        public static bool TryGetCooldownDesignGuid(ulong received, out ulong designGuid)
        {
            foreach (ulong d in BarCooldownDesignGuids)
            {
                if (received == d || received == d - PredictionOffset)
                {
                    designGuid = d;
                    return true;
                }
            }
            designGuid = 0;
            return false;
        }

        // r112 (2026-12-04) THE DESIGN-ABILITYID TRIGGER FORM. The user's clarification + the
        // client's own LogNetTraffic proved the server received EVERY cast as a ch19 reliable
        // AoCAbilityComponent::ServerTriggerAbility, but the r29 byte-grep detector (BC 73 0F F1)
        // went BLIND: this trigger form names the skill by its DESIGN DATA AbilityId, not the
        // BC730FF1 runtime-guid family. Decoded from the pasted bunches (Debugging/r112_trigger_decode.py):
        // the Quick Wit cast bunch carries the u64 0x5429E58601CD0000 (ActionbarSlotTable e0 AbilityId,
        // design family 0x5429E586...) as its i64 AbilityGuid PARAM at a VARIABLE offset (observed byte
        // 21 of the 613-bit form), instance id (steps 3/5/7/9/11) in the dword right after.
        // r113 CORRECTION: the "F10F73BC family absent at every offset" reading was capture-specific,
        // NOT a law - the SAME trigger form carries the runtime ability guid at byte 12 TOO, and that
        // guid's LOW DWORD IS SESSION-VARIABLE (0x3EF01A9C230AB47C in one session, 0x3EF01A9DF10F73BC
        // in the r112/r113-era sessions - the r29f "per-weapon, re-arm" note was really per-session).
        // So the BC 73 0F F1 grep is session-fragile AND, when present, rides the same bunch as the
        // design id - the two forms are NOT disjoint; the DESIGN AbilityId is the stable identifier
        // and takes EMISSION PRIORITY (GameServer.cs r113). The cooldown array's CooldownInst:AbilityGuid
        // should be keyed by THIS id (the client's own keying), not the r49-inferred F10F73BC design guid
        // (an inference; the genuine Cooldowns capture is zero bits, so no capture ever pinned the key).
        // Echo the received AbilityId.
        // Set = the bar spells with a server-authoritative cooldown, keyed by DESIGN AbilityId.
        private static readonly (ulong AbilityId, string Name)[] BarCooldownAbilityIds =
        {
            (0x5429E58601CD0000UL, "Quick Wit"),
        };

        /// <summary>THE EFFECTIVE BAR-TRIGGER SET (round 121 - the Generic Ability Catalog seam):
        /// the r112 statics (always, the fallback + the live-PROVEN Quick Wit row) UNION the
        /// catalog's resolved-cooldown rows - ONLY when catalogEnabled (AOC_CH77_COOLDOWN_FROM_
        /// CATALOG, default OFF = byte-identical baseline). The catalog rows' cooldown-field
        /// attribution is UNVERIFIED offline (PLAN M5) - a cast of a non-bar ability cannot
        /// arrive as its design id in practice (the client names what its bar fires), so the
        /// extension adds ids the client would echo only for real casts; a wrong DURATION for a
        /// hit row stays the honest caveat of the same M5 dig.</summary>
        public static IReadOnlyList<(ulong AbilityId, string Name)> BarTriggerSet(AbilityCatalog? catalog, bool catalogEnabled)
        {
            if (catalog is null || !catalogEnabled) { return BarCooldownAbilityIds; }
            var set = new List<(ulong, string)>(BarCooldownAbilityIds);
            var known = new HashSet<ulong>(BarCooldownAbilityIds.Select(t => t.AbilityId));
            foreach (Store.Ability row in catalog.ResolvedCooldownRows)
            {
                if (row.DesignGuid is ulong guid && known.Add(guid))
                {
                    set.Add((guid, row.DisplayName is { Length: > 0 } dn ? dn : row.Name));
                }
            }
            return set;
        }

        /// <summary>r112: byte-scan a reliable ServerTriggerAbility payload for a bar-spell DESIGN
        /// AbilityId. The id sits at a variable offset (bit-packing shifts the param), so this scans
        /// every byte offset (the id itself is stored byte-aligned within the param stream). Returns
        /// the id + its offset. r113: NOT disjoint from the runtime-guid form - a real bar-cast bunch
        /// carries BOTH (guid at byte 12, design id at byte 21); this is the STABLE id and the call
        /// site checks it FIRST (the BC730FF1 low dword is session-variable - never key on it when
        /// a design id is present).</summary>
        public static bool TryDetectBarTriggerAbilityId(byte[] payload, out ulong abilityId, out int offset)
            => TryDetectBarTriggerAbilityId(payload, catalog: null, out abilityId, out offset);

        /// <summary>r121 catalog-aware form: scans the EFFECTIVE trigger set (statics, plus the
        /// catalog's resolved-cooldown rows under AOC_CH77_COOLDOWN_FROM_CATALOG). Single pass:
        /// every byte-aligned u64 is tested against the id set (the set membership replaces the
        /// per-id scans - same first-match semantics for the static-only baseline? NO - the
        /// baseline returns the FIRST ID's earliest offset; with a set, the earliest OFFSET wins.
        /// For the single-row statics the two are identical (one id); with the extension the
        /// earliest-offset rule is the natural scan law).</summary>
        public static bool TryDetectBarTriggerAbilityId(byte[] payload, AbilityCatalog? catalog, out ulong abilityId, out int offset)
        {
            IReadOnlyList<(ulong AbilityId, string Name)> set =
                BarTriggerSet(catalog, Protocol.Emit.GameplayCooldownReplyEmitter.FromCatalogEnabled());
            if (set.Count == 1)
            {
                // baseline fast path: exact r112 semantics (single id)
                ulong id = set[0].AbilityId;
                for (int off = 0; off + 8 <= payload.Length; off++)
                {
                    if (BitConverter.ToUInt64(payload, off) == id)
                    {
                        abilityId = id;
                        offset = off;
                        return true;
                    }
                }
                abilityId = 0;
                offset = -1;
                return false;
            }
            var ids = new HashSet<ulong>(set.Select(t => t.AbilityId));
            for (int off = 0; off + 8 <= payload.Length; off++)
            {
                if (ids.Contains(BitConverter.ToUInt64(payload, off)))
                {
                    abilityId = BitConverter.ToUInt64(payload, off);
                    offset = off;
                    return true;
                }
            }
            abilityId = 0;
            offset = -1;
            return false;
        }

        /// <summary>r112: name a bar-spell DESIGN AbilityId for the detector marker line.</summary>
        public static string GetDesignAbilityName(ulong abilityId) => GetDesignAbilityName(abilityId, null);

        /// <summary>r121: catalog-first naming (diagnostic only - no wire effect): a resolved
        /// catalog row names by DisplayName (fallback the record tail), else the statics, else
        /// the generic unknown marker.</summary>
        public static string GetDesignAbilityName(ulong abilityId, AbilityCatalog? catalog)
        {
            if (catalog is not null && catalog.TryGetByDesignGuid(abilityId, out Store.Ability? row))
            {
                return row.DisplayName is { Length: > 0 } dn ? dn : row.Name;
            }
            foreach ((ulong id, string n) in BarCooldownAbilityIds)
            {
                if (id == abilityId) return n;
            }
            return "Unknown Design Ability";
        }
    }
}
