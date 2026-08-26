namespace Aoc.Store
{
    /// <summary>
    /// Persistent entity: the active character selection for a play session.
    /// Primary correlation is `Token` (the PlayReply.game_connection_token, which
    /// the game client carries into the StatelessConnect handshake). `ClientKey`
    /// (UDP remote) and `CharId` (handshake CharId) are captured when available.
    /// </summary>
    public sealed class Selection
    {
        // EF Core primary key (not used in wire protocol).
        public int Id { get; set; }

        // The selected character's unique ID.
        public string CharacterId { get; set; } = string.Empty;

        // Unique selection token — the primary lookup key
        // Correlates with PlayReply.game_connection_token.
        public string Token { get; set; } = string.Empty;

        // UDP remote address of the client at selection time.
        public string ClientKey { get; set; } = string.Empty;

        // Handshake CharId captured when available.
        public string CharId { get; set; } = string.Empty;

        // Selection timestamp in Unix milliseconds.
        public ulong CreatedAtMs { get; set; }
    }
}
