# r37: the JSON persistence fields + the store tests
import sys

ok = []

# a. the JSON save/load: the names out, the gender bit in
p = r'src/Aoc.Services/XClient/XClientEmulator.cs'
s = open(p, encoding='utf-8').read()
old = '''                        ["gender_id"] = character.GenderId,
                        ["level"] = character.Level,
                        ["class_name"] = character.ClassName,
                        ["race_name"] = character.RaceName,
                        ["gender_name"] = character.GenderName,'''
new = '''                        ["is_female"] = character.IsFemale,
                        ["level"] = character.Level,'''
if old in s:
    s = s.replace(old, new); ok.append('a save')
old = '''                            GenderId = element.TryGetProperty("gender_id", out JsonElement g) ? g.GetUInt64() : 0,
                            Level = element.TryGetProperty("level", out JsonElement l) ? l.GetUInt32() : 1,
                            ClassName = element.TryGetProperty("class_name", out JsonElement cn) ? cn.GetString() ?? string.Empty : string.Empty,
                            RaceName = element.TryGetProperty("race_name", out JsonElement rn) ? rn.GetString() ?? string.Empty : string.Empty,
                            GenderName = element.TryGetProperty("gender_name", out JsonElement gn) ? gn.GetString() ?? string.Empty : string.Empty,'''
new = '''                            IsFemale = element.TryGetProperty("is_female", out JsonElement gf) && gf.GetBoolean(),
                            Level = element.TryGetProperty("level", out JsonElement l) ? l.GetUInt32() : 1,'''
if old in s:
    s = s.replace(old, new); ok.append('a load')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# b. the StoreTests: the Sample + the class-name assert
p = r'src/Aoc.Store.Tests/StoreTests.cs'
s = open(p, encoding='utf-8').read()
old = '''            ArchetypeId = 17749,
            RaceId = 2,
            GenderId = 1,
            Level = 5,
            ClassName = "Fighter",
            RaceName = "Kaelar",
            GenderName = "Male",
            CreatedAtMs = 12345,'''
new = '''            ArchetypeId = 17749,
            RaceId = 2,
            IsFemale = false,
            Level = 5,
            CreatedAtMs = 12345,'''
if old in s:
    s = s.replace(old, new); ok.append('b sample')
old = '''            Assert.Equal("Fighter", got.ClassName);
            Assert.Equal(5u, got.Level);'''
new = '''            Assert.Equal(5u, got.Level);
            Assert.False(got.IsFemale);'''
if old in s:
    s = s.replace(old, new); ok.append('b assert')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

print('applied:', ok)
missing = [x for x in ['a save', 'a load', 'b sample', 'b assert'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
