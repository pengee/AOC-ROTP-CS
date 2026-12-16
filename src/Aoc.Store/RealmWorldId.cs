// r129 NDA-watermark program (docs/archive/PLAN - Realm Environment Watermark Review.md),
// LIVE-PROVEN 2026-12-14: the client classifies its realm environment from the WorldId it
// selects out of GetWorldsReply (IDA F2: AAoCCharacterCreationController::SelectWorld ->
// session name -> sub_6454490 token scan for {livestream,dev,qa,stag,release}; default =
// Development). Only an id containing the case-sensitive token "release" classifies as
// Production(5), the one environment where the client does NOT paint the NDA overlay
// (gate sub_6994250 IsNonProduction -> sub_668DA80 creates NDAOverlayClass at HUD+0xCD8).
// So the realm name itself is the server-side setting: we advertise the release-shaped id
// and no client-side override/config is needed (the earlier AOC_REALM_ENVIRONMENT ini
// lever proved the classifier live and is retired; AOC_WORLD_ID_PROD_SHAPE never ran).
// The same id must match the stored roster rows (r127 one-site-consistency law: the
// client echoes the advertised id in GetCharactersRequest and we filter on it), so
// CharacterStore.Initialize re-keys any legacy rows on startup.
namespace Aoc.Store
{
    /// <summary>
    /// The realm world id pair: <see cref="Default"/> (release-shaped, advertised +
    /// stored) and <see cref="Legacy"/> (pre-r129 id, migration source only). Lives in
    /// Aoc.Store so both the store migration and the XClient advertisement use ONE
    /// source of truth (Aoc.Store must not reference Aoc.Services).
    /// </summary>
    public static class RealmWorldId
    {
        // The pre-r129 id (no env token -> client classified Development -> watermark).
        // Kept only as the reconciliation source for databases created before the flip.
        public const string Legacy = "aoc-emu-uswest0-local";

        // The advertised/stored id: carries the client's case-sensitive "release" token,
        // so GetEnvironment resolves Production and the NDA overlay is never created.
        public const string Default = "aoc-release-uswest0-local";
    }
}
