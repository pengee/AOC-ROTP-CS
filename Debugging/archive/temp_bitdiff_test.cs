using System;
using Aoc.Protocol.Replication;
using System.IO;

var capture = @"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin";
var emit = capture; // self-diff for sanity
var output = @"D:\DEV\AOC\AOC-ROTP-CS\Debugging\output\bitdiff_self.md";
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
BitDiff.Compare(capture, emit, output);
Console.WriteLine("Done: " + output);
