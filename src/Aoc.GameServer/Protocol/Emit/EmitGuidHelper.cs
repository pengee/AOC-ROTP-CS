using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    public static class EmitGuidHelper
    {
        /// <summary>
        /// Emits a sub-object/class GUID using export tracker when available.
        /// If tracker.IsKnown(channel, objectId) → WriteSip(index)
        /// Else → WriteSip(0x10000) + full 128-bit GUID + tracker.RegisterGuid()
        /// </summary>
        public static void EmitSubGuid(Ue5BitWriter w, NetGuidExportTracker? tracker, int channel, FIntrepidNetworkGUID guid)
        {
            if (guid.ObjectId == 0)
            {
                // NULL GUID — emit flat 0
                w.WriteSip(0);
                return;
            }

            if (tracker != null && tracker.IsKnown(channel, guid.ObjectId))
            {
                // GUID already exported — emit SIP index
                ContentBlockReader.NetworkGuid trackerGuid = ToTrackerGuid(guid);
                uint index = tracker.RegisterGuid(channel, trackerGuid);
                w.WriteSip(index);
            }
            else
            {
                // New GUID — emit SIP sentinel + full 128-bit GUID, then register
                w.WriteSip(0x10000);
                IntrepidNetGuid.Write(w, guid);
                if (tracker != null)
                {
                    ContentBlockReader.NetworkGuid trackerGuid = ToTrackerGuid(guid);
                    tracker.RegisterGuid(channel, trackerGuid);
                }
            }
        }

        /// <summary>
        /// Emits a class GUID using export tracker.
        /// </summary>
        public static void EmitClassGuid(Ue5BitWriter w, NetGuidExportTracker? tracker, int channel, FIntrepidNetworkGUID guid) => EmitSubGuid(w, tracker, channel, guid);

        private static ContentBlockReader.NetworkGuid ToTrackerGuid(FIntrepidNetworkGUID g) => new()
        {
            ObjectId = g.ObjectId,
            ServerId = g.ServerId,
            Randomizer = g.Randomizer,
        };
    }
}
