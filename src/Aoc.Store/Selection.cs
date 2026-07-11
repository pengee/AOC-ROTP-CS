// Persistent entity: the active character selection for a play session.
// Primary correlation is `Token` (the PlayReply.game_connection_token, which
// the game client carries into the StatelessConnect handshake). `ClientKey`
// (UDP remote) and `CharId` (handshake CharId) are captured when available.

namespace Aoc.Store;

public sealed class Selection
{
    public int Id { get; set; }
    public string CharacterId { get; set; } = "";
    public string Token { get; set; } = "";
    public string ClientKey { get; set; } = "";
    public string CharId { get; set; } = "";
    public ulong CreatedAtMs { get; set; }
}
