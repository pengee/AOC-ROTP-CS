# tools/ — registry

Analysis tools kept out of the server runtime. Every C# tool is a project in
`AOC-ROTP-CS.sln`; every tool (C# or Python) is a row in the table below; no tool
hardcodes an absolute path (command-line args with repo-relative defaults, resolved
against the checkout root). See `tools/DOX_AGENTS.md` for the rules.

| Tool | Kind | Purpose | Run |
|------|------|---------|-----|
| `EmitGen/` | C# | Emits one PC V3 spawn block with the current `PcV3BlockGenerator` and bit-diffs it against the `captured_pc_spawn_reassembled.bin` fixture (zero-divergence check) | `dotnet run --project tools/EmitGen [capture.bin emit.bin bitdiff.md]` |
| `SchemaGenerator/` | Python | Generates `PcSchema.Generated.cs` from `aoc_pc_properties.json` (produced by `Debugging/ida_extract_aocpc_properties.py`) | `python tools/SchemaGenerator/generate_schema.py --input <aoc_pc_properties.json> --output src/Aoc.GameServer/Protocol/Schema/PcSchema.Generated.cs` |
| `WireFormatAnalyzer/` | C# | Bit-walks the 9 known chat packets in `replay_data.bin`: bunch headers, V3 block headers, FString candidates, actor-root decode | `dotnet run --project tools/WireFormatAnalyzer [replay_data.bin]` |

Notes:

- `EmitGen` defaults point at tracked fixtures; its two outputs land in
  `Debugging/output/` (regenerable, gitignored).
- `SchemaGenerator` needs the IDA-side extraction step first; the JSON input is a
  `Debugging/` artifact.
- One-shot scripts that don't deserve a tool project belong in `Debugging/` (see
  `Debugging/DOX_AGENTS.md`).
