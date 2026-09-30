using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;

// Replicate the test vector from BunchFramingWalkerTests.cs:64-70
byte[] bunch = new byte[3];
bunch[0] = 0b0000_1110;  // 0x0E
bunch[1] = 0b0101_0100;  // 0x54

Console.WriteLine($"bytes: {Convert.ToHexString(bunch)}");
Console.WriteLine($"byte 0 bits (LSB first): {bunch[0]:08b} = bit 0:{bunch[0] & 1} bit 1:{(bunch[0] >> 1) & 1} bit 2:{(bunch[0] >> 2) & 1} bit 3:{(bunch[0] >> 3) & 1} bit 4:{(bunch[0] >> 4) & 1} bit 5:{(bunch[0] >> 5) & 1} bit 6:{(bunch[0] >> 6) & 1} bit 7:{(bunch[0] >> 7) & 1}");
Console.WriteLine($"byte 1 bits (LSB first): {bunch[1]:08b} = bit 8:{bunch[1] & 1} bit 9:{(bunch[1] >> 1) & 1} bit 10:{(bunch[1] >> 2) & 1} bit 11:{(bunch[1] >> 3) & 1} bit 12:{(bunch[1] >> 4) & 1} bit 13:{(bunch[1] >> 5) & 1} bit 14:{(bunch[1] >> 6) & 1} bit 15:{(bunch[1] >> 7) & 1}");

int s = 0;
int contentStartBit = 0;
int contentBitCount = 17;
int probeBit = contentStartBit + s;
Console.WriteLine($"probeBit = {probeBit}");

// Trace what ReadBlock does
var probeReader = new Ue5BitReader(bunch, bunch.Length * 8);
probeReader.SetBunchEnd(probeBit + (contentBitCount - s));
probeReader.Position = probeBit;

int b0 = (bunch[probeBit >> 3] >> (probeBit & 7)) & 1;
int b1 = (bunch[(probeBit + 1) >> 3] >> ((probeBit + 1) & 7)) & 1;
Console.WriteLine($"bits at probeBit: b0={b0} b1={b1} → pattern = [{b0}][{b1}]");

// Now call the actual probe
int shift = BunchFramingWalker.ProbeBunchShift(bunch, contentStartBit, contentBitCount);
Console.WriteLine($"ProbeBunchShift returned: {shift}");
