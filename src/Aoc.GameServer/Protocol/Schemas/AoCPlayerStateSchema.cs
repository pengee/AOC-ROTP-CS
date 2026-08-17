namespace Aoc.GameServer.Protocol.Schemas
{
    public static class AoCPlayerStateSchema
    {
        public static readonly IReadOnlyList<ReplicationProperty> Properties = new List<ReplicationProperty>
        {
            new(0, "ItemLocationType", "EItemLocation", 0x0290, 0x0001, "Net,ZeroConstructor,Transient,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(1, "StorageMaxStackSizeModifiers", "TArray<FStorageMaxStackSizeModifier>", 0x0298, 0x0010, "Net,ZeroConstructor,NativeAccessSpecifierPublic"),
            new(2, "AppearanceIDs", "TArray<FAppearanceId>", 0x06D8, 0x0010, "Net,ZeroConstructor,RepNotify,NativeAccessSpecifierPrivate"),
            new(3, "SharedAppearanceInfoId", "FAppearanceInfoId", 0x06E8, 0x0018, "Net,RepNotify,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(4, "bForceHideHeldItems", "uint8 bitfield", 0x09C0, 0x0001, "Net,Transient,RepNotify,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(5, "StatRepInt32Owner", "FStatInt32Rep", 0x06A8, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(6, "StatRepInt32ProxyOnly", "FStatInt32Rep", 0x0808, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(7, "StatRepInt32OwnerProxy", "FStatInt32Rep", 0x0968, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(8, "StatRepInt32EveryoneProxy", "FStatInt32Rep", 0x0AC8, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(9, "StatRepFloatArrayOwner", "FStatFloatArrayRep", 0x0C28, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(10, "StatRepFloatArrayProxyOnly", "FStatFloatArrayRep", 0x0D88, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(11, "StatRepFloatArrayOwnerProxy", "FStatFloatArrayRep", 0x0EE8, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(12, "StatRepFloatArrayEveryoneProxy", "FStatFloatArrayRep", 0x1048, 0x0160, "Net,Transient,NativeAccessSpecifierPrivate"),
            new(13, "CurrentEffects", "FEffectInstArray", 0x11C8, 0x0160, "Net,Transient,RepNotify,ContainsInstancedReference,NativeAccessSpecifierPrivate"),
            new(14, "CrowdControlState", "FCrowdControlState", 0x13E0, 0x00F0, "Net,Transient,RepNotify,NoDestructor,ContainsInstancedReference,NativeAccessSpecifierPrivate")
        };
    }
}
