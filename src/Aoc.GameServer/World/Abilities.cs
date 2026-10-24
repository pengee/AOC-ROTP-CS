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
            //check if ability start
            string? name = Enum.GetName((AbilityIds) abilityId);

            if (string.IsNullOrEmpty(name))
            {
                name = Enum.GetName((AbilityIds) (abilityId & EndFamilyMask));
            }
            
            return string.IsNullOrEmpty(name) ? " (Unknown Ability ID)" : $" ({name})";
        }
    }
}
