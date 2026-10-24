# r36: the test rewrites for the LastPlayed model
import sys

ok = []

# --- Aoc.Store.Tests/StoreTests.cs: the three Selection tests -> the Played tests ---
p = r'src/Aoc.Store.Tests/StoreTests.cs'
s = open(p, encoding='utf-8').read()

old = '''        /// <summary>
        /// Verifies that AddSelection persists a selection and it can be retrieved by token.
        /// </summary>
        [Fact]
        public void Selection_Write_Read_ByToken()
        {
            _store.UpsertCharacter(Sample("sel-1"));
            _store.AddSelection("sel-1", "token-abc");

            var sel = _store.GetSelectionByToken("token-abc");
            Assert.NotNull(sel);
            Assert.Equal("sel-1", sel!.CharacterId);
            Assert.Equal("token-abc", sel.Token);
        }

        /// <summary>
        /// Verifies that GetSelectionByToken returns null for both a missing token and an empty string.
        /// </summary>
        [Fact]
        public void Selection_ByToken_Returns_Null_When_Absent()
        {
            Assert.Null(_store.GetSelectionByToken("missing"));
            Assert.Null(_store.GetSelectionByToken(""));
        }

        /// <summary>
        /// Verifies that GetLatestSelection returns the most recently added selection
        /// when two characters have selections.
        /// </summary>
        [Fact]
        public void LatestSelection_Returns_Most_Recent()
        {
            _store.UpsertCharacter(Sample("old"));
            _store.UpsertCharacter(Sample("new"));
            _store.AddSelection("old", "tok-old");
            _store.AddSelection("new", "tok-new");

            var latest = _store.GetLatestSelection();
            Assert.NotNull(latest);
            Assert.Equal("new", latest!.CharacterId);
        }'''
new = '''        /// <summary>
        /// Verifies that MarkPlayed stamps LastPlayedMs and GetLatestPlayedCharacter
        /// returns the most recently played character (round 36: the Selections table
        /// replaced by Characters.LastPlayedMs).
        /// </summary>
        [Fact]
        public void MarkPlayed_Updates_Timestamp_And_LatestPlayed_Returns_Most_Recent()
        {
            _store.UpsertCharacter(Sample("old"));
            _store.UpsertCharacter(Sample("new"));

            Assert.Null(_store.GetLatestPlayedCharacter());

            _store.MarkPlayed("old");
            Assert.Equal("old", _store.GetLatestPlayedCharacter()!.CharacterId);

            _store.MarkPlayed("new");
            Assert.Equal("new", _store.GetLatestPlayedCharacter()!.CharacterId);

            Character? played = _store.GetCharacter("new");
            Assert.NotNull(played);
            Assert.True(played!.LastPlayedMs > 0);
        }

        /// <summary>
        /// Verifies that MarkPlayed is a no-op for an unknown character id.
        /// </summary>
        [Fact]
        public void MarkPlayed_UnknownCharacter_Is_NoOp()
        {
            _store.MarkPlayed("does-not-exist");
            Assert.Null(_store.GetLatestPlayedCharacter());
        }'''
if old in s:
    s = s.replace(old, new); ok.append('storetests')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# --- Aoc.Services.Tests/XClientStoreTests.cs: the token-by-selection -> the token map ---
p = r'src/Aoc.Services.Tests/XClientStoreTests.cs'
s = open(p, encoding='utf-8').read()
old = '''                // The PlayReply token is recorded as the active selection, keyed for
                // the game server to look up via cs.Token.
                Selection? selection = store.GetSelectionByToken(final.GameConnectionToken);
                Assert.NotNull(selection);
                Assert.Equal(id, selection!.CharacterId);'''
new = '''                // The PlayReply token resolves to the played character via the
                // emulator's in-memory token map (round 36: the Selections table retired).
                Assert.True(emu.TryGetCharacterIdByToken(final.GameConnectionToken, out string? mappedId));
                Assert.Equal(id, mappedId);'''
if old in s:
    s = s.replace(old, new); ok.append('xclientstore')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

print('applied:', ok)
missing = [x for x in ['storetests', 'xclientstore'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
