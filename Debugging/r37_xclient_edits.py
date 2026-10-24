# r37: the services layer (the StoredCharacter + the XClientEmulator)
import sys

p = r'src/Aoc.Services/XClient/StoredCharacter.cs'
s = open(p, encoding='utf-8').read()
ok = []
old = '''        // Gender ID (1=Male, 2=Female).
        public ulong GenderId;
'''
new = '''        // The game has exactly two genders; the wire encoding is 1 = male, 2 = female.
        public bool IsFemale;
'''
if old in s:
    s = s.replace(old, new); ok.append('storedchar-gender')
old = '''        // Class name extracted from CreateInfoRaw JSON (e.g., "Tank", "Mage").
        public string ClassName = "";

        // Race name extracted from CreateInfoRaw JSON (e.g., "Kaelar", "Vellum").
        public string RaceName = "";

        // Gender name extracted from CreateInfoRaw JSON ("Male" or "Female").
        public string GenderName = "";
'''
new = '''        // (round 37: the class/race/gender display names moved to the Archetypes/Races
        // lookup tables; the wire ids + the gender bit live here.)
'''
if old in s:
    s = s.replace(old, new); ok.append('storedchar-names')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# --- the XClientEmulator ---
p = r'src/Aoc.Services/XClient/XClientEmulator.cs'
s = open(p, encoding='utf-8').read()

# a. the gender wire encode (the nested field 100 field 2)
old = '''            RawProtoCodec.EncodeUint64(result, 2, character.GenderName == "Female" ? 2u : 1u);'''
new = '''            RawProtoCodec.EncodeUint64(result, 2, character.IsFemale ? 2u : 1u);'''
if old in s:
    s = s.replace(old, new); ok.append('a gender-wire')

# b. ExtractCreateInfo: the tuple return + IsFemale + the RaceId stamp
old = '''        private static void ExtractCreateInfo(StoredCharacter character)
        {
            string json = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw);
        
            if (json.Length == 0) { return; }
        
            // Parse the JSON presetGuid to extract class, race, and gender.
            character.ClassName = RawProtoCodec.ExtractJsonString(json, "class");
            character.RaceName = RawProtoCodec.ExtractJsonString(json, "race");
            character.GenderName = RawProtoCodec.ExtractJsonString(json, "gender");
        
            if (character.ClassName.Length != 0)
            {
                character.ArchetypeId = ArchetypeNameToId(character.ClassName);
            }
        }'''
new = '''        private static (string ClassName, string RaceName) ExtractCreateInfo(StoredCharacter character)
        {
            string json = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw);

            if (json.Length == 0) { return (string.Empty, string.Empty); }

            // Parse the JSON presetGuid to extract class, race, and gender.
            string className = RawProtoCodec.ExtractJsonString(json, "class");
            string raceName = RawProtoCodec.ExtractJsonString(json, "race");
            character.IsFemale = RawProtoCodec.ExtractJsonString(json, "gender") == "Female";

            if (className.Length != 0)
            {
                character.ArchetypeId = ArchetypeNameToId(className);
            }
            character.RaceId = ExtractRaceId(character);
            return (className, raceName);
        }'''
if old in s:
    s = s.replace(old, new); ok.append('b extract')

# b2. the ExtractCreateInfo summary block (the void -> the tuple wording)
old = '''        /// <summary>
        /// Extracts class, race, and gender from the CreateInfoRaw JSON blob, then computes
        /// the archetype ID from the class name using ArchetypeNameToId.
        /// </summary>
        /// <param name="character">The stored character to populate with extracted info.</param>'''
new = '''        /// <summary>
        /// Extracts class, race, and gender from the CreateInfoRaw JSON blob, then computes
        /// the archetype ID from the class name using ArchetypeNameToId and the race id from
        /// the create-info's field 4. Returns the display names for the Archetypes/Races
        /// lookup upserts (round 37: the names live on the lookup rows, not the character).
        /// </summary>
        /// <param name="character">The stored character to populate with extracted info.</param>'''
if old in s:
    s = s.replace(old, new); ok.append('b2 summary')

# c. the create flow: the lookup upserts + the store write ordering
old = '''            // Extract class/race/gender from the CreateCharacterInfoRaw JSON to set archetype.
            ExtractCreateInfo(character);

            lock (_charactersLock)
            {
                _characters.Add(character);
                SaveCharacters();
            }

            // Persist to the EF Core store if present.
            _store?.UpsertCharacter(ToCharacter(character));'''
new = '''            // Extract class/race/gender from the CreateCharacterInfoRaw JSON to set the
            // archetype/race wire ids + the gender bit; the display names land on the
            // Archetypes/Races lookup rows (round 37).
            (string createClassName, string createRaceName) = ExtractCreateInfo(character);
            if (createClassName.Length != 0)
            {
                _store?.UpsertArchetype(character.ArchetypeId, createClassName);
            }
            if (createRaceName.Length != 0)
            {
                _store?.UpsertRace(character.RaceId, createRaceName);
            }

            lock (_charactersLock)
            {
                _characters.Add(character);
                SaveCharacters();
            }

            // Persist to the EF Core store if present.
            _store?.UpsertCharacter(ToCharacter(character));'''
if old in s:
    s = s.replace(old, new); ok.append('c create-flow')

# d. the mappers
old = '''            ArchetypeId = character.ArchetypeId,
            RaceId = character.RaceId,
            GenderId = character.GenderId,
            Level = character.Level,
            ClassName = character.ClassName,
            RaceName = character.RaceName,
            GenderName = character.GenderName,
            CreatedAtMs = character.CreatedAtMs,
            LastPlayedMs = character.LastPlayedMs,
            CustomizationJson = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw),'''
new = '''            ArchetypeId = character.ArchetypeId,
            RaceId = character.RaceId,
            IsFemale = character.IsFemale,
            Level = character.Level,
            CreatedAtMs = character.CreatedAtMs,
            LastPlayedMs = character.LastPlayedMs,
            CustomizationJson = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw),'''
if old in s:
    s = s.replace(old, new); ok.append('d tocharacter')

old = '''            ArchetypeId = character.ArchetypeId,
            RaceId = character.RaceId,
            GenderId = character.GenderId,
            Level = character.Level,
            ClassName = character.ClassName,
            RaceName = character.RaceName,
            GenderName = character.GenderName,
        };'''
new = '''            ArchetypeId = character.ArchetypeId,
            RaceId = character.RaceId,
            IsFemale = character.IsFemale,
            Level = character.Level,
        };'''
if old in s:
    s = s.replace(old, new); ok.append('d tostored')

open(p, 'w', encoding='utf-8', newline='\n').write(s)
print('applied:', ok)
missing = [x for x in ['storedchar-gender', 'storedchar-names', 'a gender-wire', 'b extract', 'b2 summary', 'c create-flow', 'd tocharacter', 'd tostored'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
