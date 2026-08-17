namespace Aoc.GameServer.Protocol.Schemas
{
    public record ReplicationProperty(int Handle, string Name, string Type, int Offset, int Size, string Flags);
}
