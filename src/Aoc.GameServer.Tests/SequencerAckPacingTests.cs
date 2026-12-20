// r138b (2026-12-20): pins for the WINDOWED ack pacer. The 2026-12-19 triple-flag
// boot died when the strict per-bunch SendAckPaced serialized the ch19 reliable
// stream (20 consecutive '!! ack-paced send timeout' lines, 2s each) during a
// client load hitch - the client's ack was actually advancing (3392->3406->3417)
// and its wire parse was clean, but every new bunch's carrier still led the ack
// by MORE than zero, so emission serialized and the connection closed externally.
// The fix bounds in-flight instead of serializing: a carrier may be sent while it
// leads the client's cumulative ack by at most AckPaceWindow packets (the
// 2026-10-10c reliable-buffer overflow guard, window 16, stays under the ceiling
// observed when the ack was fully frozen). These tests pin the pure ring math.
using Aoc.GameServer.Net;
using Xunit;

namespace Aoc.GameServer.Tests;

public class SequencerAckPacingTests
{
    [Fact]
    public void AckEqualToCarrier_Clears()
    {
        Assert.True(NativeConnectSequencer.AckWindowClear(100, 100));
    }

    [Fact]
    public void CarrierUpToWindowAheadOfAck_Clears()
    {
        Assert.True(NativeConnectSequencer.AckWindowClear(100, 99));   // ahead 1
        Assert.True(NativeConnectSequencer.AckWindowClear(100, 84));   // ahead 16 == window
    }

    [Fact]
    public void CarrierBeyondWindowAheadOfAck_Stalls()
    {
        Assert.False(NativeConnectSequencer.AckWindowClear(100, 83));  // ahead 17
        Assert.False(NativeConnectSequencer.AckWindowClear(100, 50));  // far ahead
    }

    [Fact]
    public void AckCaughtUpOrPastCarrier_Clears()
    {
        // Half-ring convention: once (ushort)(carrier - ack) reaches 0x4000 the
        // ack is treated as having caught up / passed the carrier.
        Assert.True(NativeConnectSequencer.AckWindowClear(100, 101));   // ahead 0xFFFF
        Assert.True(NativeConnectSequencer.AckWindowClear(100, 200));   // ack far past
    }

    [Fact]
    public void WindowMath_HoldsAcrossSequenceWrap()
    {
        Assert.True(NativeConnectSequencer.AckWindowClear(0x7FF0, 0x7FE0)); // ahead 16
        Assert.False(NativeConnectSequencer.AckWindowClear(5, 0xFFF0));     // ahead 21 across ring start
        Assert.True(NativeConnectSequencer.AckWindowClear(0, 0xFFF8));      // ahead 8 across ring start
    }

    [Fact]
    public void PaceWindow_IsSixteen()
    {
        Assert.Equal(16, NativeConnectSequencer.AckPaceWindow);
    }
}
