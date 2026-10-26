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
    }
}
