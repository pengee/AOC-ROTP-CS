using System.Text.Json;

namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Bidirectional resolver between UE5 <c>FName</c> ComparisonIndex values and their string
    /// names, backed by the offline dictionary extracted from the live client's UE5.6
    /// <c>FNamePool</c> (<c>docs/reference/fname_dictionary.json</c>, produced by the per-block
    /// memory dump + offline parser documented in <c>docs/ida/FName_Pool_Dump.md</c>).
    ///
    /// Serves BOTH pipelines:
    ///   - READ (decode): <see cref="Resolve"/> / <see cref="ResolveEName"/> turn a wire index or
    ///     an <c>EName[n]</c> token into a human-readable name.
    ///   - WRITE (emit): <see cref="TryGetIndex"/> maps a name back to its ComparisonIndex, and
    ///     <see cref="Write"/> / <see cref="ReadFName"/> are the exact inverse pair for emitting /
    ///     reading an on-wire <c>FName</c> (used for RPC names and property-replication command
    ///     FNames on channel 3).
    ///
    /// Path resolution (configurable, user note #1): explicit <paramref name="path"/> →
    /// env <c>AOC_FNAME_DICTIONARY</c> → <c>fname_dictionary.json</c> beside the exe
    /// (<c>AppContext.BaseDirectory</c>) → walk up from the exe / current directory to
    /// <c>docs/reference/fname_dictionary.json</c>.
    /// </summary>
    public static class FNameResolver
    {
        /// <summary>Largest index the client treats as a hardcoded <c>EName</c> (UE5
        /// <c>MaxNetworkedHardcodedName</c> = 0x2BF = 703). Indices above this are pool names.</summary>
        public const int MaxHardcoded = 0x2BF;

        private const string EnvVar = "AOC_FNAME_DICTIONARY";
        private const string FileName = "fname_dictionary.json";

        private static readonly object Lock = new();
        private static Dictionary<int, string>? _indexToName;
        private static Dictionary<string, int>? _nameToIndex;
        private static string? _loadedPath;
        // One-shot flag so a missing dictionary is only attempted once (no repeated file IO on
        // every resolve call); set under Lock by EnsureLoadedOnce.
        private static int _loadAttempted;

        /// <summary>
        /// Engine static EName table (UE5.6, indices 0..703) for the hardcoded names the pool
        /// dictionary does not always carry. The FNamePool is sparse at the low indices (it only
        /// holds the names that were actually registered), so hardcoded channel/class names such
        /// as <see cref="MaxHardcoded"/>-bounded indices resolve through this table. Only
        /// ground-truthed indices are listed (the property types are confirmed by the pool dump at
        /// their canonical EName indices; <c>Actor</c>=102 is the universal UE core constant); any
        /// other index not present here falls back to an <c>EName[n]</c> / <c>FName[n]</c> token.
        /// </summary>
        private static readonly Dictionary<int, string> HardcodedNames = new()
        {
            { 0, "None" },
            { 3, "ByteProperty" },
            { 10, "IntProperty" },
            { 17, "BoolProperty" },
            { 24, "FloatProperty" },
            { 32, "ObjectProperty" },
            { 40, "NameProperty" },
            { 47, "DelegateProperty" },
            { 56, "DoubleProperty" },
            { 64, "ArrayProperty" },
            { 72, "StructProperty" },
            { 80, "VectorProperty" },
            { 88, "RotatorProperty" },
            { 97, "StrProperty" },
            { 104, "TextProperty" },
            { 102, "Actor" },
        };

        /// <summary>Reverse of <see cref="HardcodedNames"/> — name → hardcoded EName index.
        /// Used by the bunch-header channel-name emitter (<c>ParseStaticName</c> form), which must
        /// write the engine <c>EName</c> index (e.g. <c>Actor</c> = 102), NOT the pool index that
        /// <see cref="TryGetIndex"/> would return for the same string.</summary>
        private static readonly Dictionary<string, int> HardcodedNameToIndex = new()
        {
            { "None", 0 },
            { "ByteProperty", 3 },
            { "IntProperty", 10 },
            { "BoolProperty", 17 },
            { "FloatProperty", 24 },
            { "ObjectProperty", 32 },
            { "NameProperty", 40 },
            { "DelegateProperty", 47 },
            { "DoubleProperty", 56 },
            { "ArrayProperty", 64 },
            { "StructProperty", 72 },
            { "VectorProperty", 80 },
            { "RotatorProperty", 88 },
            { "StrProperty", 97 },
            { "TextProperty", 104 },
            { "Actor", 102 },
        };

        /// <summary>True once the dictionary has been loaded successfully.</summary>
        public static bool IsLoaded
        {
            get
            {
                lock (Lock)
                {
                    return _indexToName != null;
                }
            }
        }

        /// <summary>The path the dictionary was last loaded from, or null if not loaded.</summary>
        public static string? LoadedPath
        {
            get
            {
                lock (Lock)
                {
                    return _loadedPath;
                }
            }
        }

        /// <summary>
        /// Self-initialize: attempt to load the dictionary exactly once, on first use. This wires
        /// the resolver into the decode/emit paths without requiring an explicit startup call or
        /// bloating server startup — the first resolve call (e.g. the first ch3 bunch decoded)
        /// triggers the (best-effort, never-throwing) load. If no dictionary is found the flag
        /// prevents repeated file IO and the resolver falls back to legacy <c>EName[n]</c> /
        /// <c>FName[n]</c> tokens.
        /// </summary>
        private static void EnsureLoadedOnce()
        {
            if (_indexToName != null) return;
            if (Interlocked.Exchange(ref _loadAttempted, 1) == 0)
            {
                Load();
            }
        }

        /// <summary>
        /// Resolve the default dictionary path WITHOUT loading it. Returns null when no candidate
        /// exists (caller can then decide whether the resolver is required).
        /// </summary>
        public static string? DefaultPath()
        {
            return ResolvePath(null);
        }

        /// <summary>
        /// Load (or reload) the dictionary. Thread-safe. When <paramref name="path"/> is null the
        /// <see cref="DefaultPath"/> fallback chain is used. Returns true if a dictionary was
        /// loaded; false when no candidate file could be found (the resolver simply stays empty).
        /// Never throws on a missing file.
        /// </summary>
        public static bool Load(string? path = null)
        {
            string? resolved = ResolvePath(path);
            if (resolved == null || !File.Exists(resolved))
            {
                return false;
            }

            var raw = File.ReadAllText(resolved);
            Dictionary<string, string>? dict =
                JsonSerializer.Deserialize<Dictionary<string, string>>(raw);
            if (dict == null)
            {
                return false;
            }

            var i2n = new Dictionary<int, string>(dict.Count);
            var n2i = new Dictionary<string, int>(dict.Count);
            foreach (var kvp in dict)
            {
                if (!int.TryParse(kvp.Key, out int idx)) continue;
                i2n[idx] = kvp.Value;
                // Reverse map: first occurrence of a name wins (FName permits duplicate names
                // with distinct numbers; we keep one representative index).
                if (!n2i.ContainsKey(kvp.Value)) n2i[kvp.Value] = idx;
            }

            lock (Lock)
            {
                _indexToName = i2n;
                _nameToIndex = n2i;
                _loadedPath = resolved;
            }

            return true;
        }

        /// <summary>
        /// READ: resolve a ComparisonIndex to its name. With <paramref name="number"/> &gt; 0 the
        /// name is returned as <c>baseName_number</c>. When the dictionary is unavailable or the
        /// index is unknown, a legacy fallback is returned so callers still get a stable token:
        /// <c>None</c> for 0, <c>EName[n]</c> for hardcoded indices (≤ <see cref="MaxHardcoded"/>),
        /// otherwise <c>FName[n]</c>.
        /// </summary>
        public static string Resolve(int comparisonIndex, int number = 0)
        {
            EnsureLoadedOnce();
            string? baseName = null;
            lock (Lock)
            {
                if (_indexToName != null && _indexToName.TryGetValue(comparisonIndex, out var n))
                {
                    baseName = n;
                }
            }

            if (baseName != null)
            {
                return number == 0 ? baseName : $"{baseName}_{number}";
            }

            if (comparisonIndex == 0) return "None";
            if (comparisonIndex <= MaxHardcoded)
            {
                if (HardcodedNames.TryGetValue(comparisonIndex, out var hn))
                {
                    return number == 0 ? hn : $"{hn}_{number}";
                }

                return $"EName[{comparisonIndex}]";
            }

            return $"FName[{comparisonIndex}]";
        }

        /// <summary>
        /// READ: resolve to a name, returning false (and a legacy fallback in
        /// <paramref name="name"/>) when the index is unknown or the dictionary is unloaded.
        /// </summary>
        public static bool TryResolve(int comparisonIndex, out string name, int number = 0)
        {
            EnsureLoadedOnce();
            lock (Lock)
            {
                if (_indexToName != null && _indexToName.TryGetValue(comparisonIndex, out var baseName))
                {
                    name = number == 0 ? baseName : $"{baseName}_{number}";
                    return true;
                }
            }

            if (comparisonIndex >= 0 && comparisonIndex <= MaxHardcoded &&
                HardcodedNames.TryGetValue(comparisonIndex, out var hn))
            {
                name = number == 0 ? hn : $"{hn}_{number}";
                return true;
            }

            name = Resolve(comparisonIndex, number);
            return false;
        }

        /// <summary>
        /// READ: turn an <c>EName[n]</c> token into its resolved name; any other string passes
        /// through unchanged. Useful for enriching log lines that already print
        /// <c>PacketParser.ParseStaticName</c> output.
        /// </summary>
        public static string ResolveEName(string token)
        {
            if (token.Length > 7 && token.StartsWith("EName[", StringComparison.Ordinal) && token.EndsWith("]", StringComparison.Ordinal))
            {
                string inner = token.Substring(6, token.Length - 7);
                if (int.TryParse(inner, out int idx))
                {
                    return Resolve(idx);
                }
            }

            return token;
        }

        /// <summary>True when <paramref name="index"/> is a hardcoded <c>EName</c> (≤ <see cref="MaxHardcoded"/>).</summary>
        public static bool IsHardcoded(int index) => index >= 0 && index <= MaxHardcoded;

        /// <summary>
        /// WRITE (channel-name form): reverse-lookup a hardcoded <c>EName</c> index from its name.
        /// Returns false for names that are not engine ENames — the caller (the bunch-header
        /// channel-name emitter) then falls back to its numeric <see cref="EmitContext"/> fields.
        /// Distinct from <see cref="TryGetIndex"/>: that returns the <em>pool</em> index for names
        /// like <c>Actor</c> (531), which is NOT what <c>ParseStaticName</c>'s channel-name wire
        /// form expects (it wants EName 102).
        /// </summary>
        public static bool TryGetHardcodedIndex(string name, out int enameIndex)
            => HardcodedNameToIndex.TryGetValue(name, out enameIndex);

        /// <summary>
        /// WRITE: map a name (with optional numeric <paramref name="number"/> suffix) back to its
        /// ComparisonIndex. Returns false when the dictionary is unloaded or the name is unknown —
        /// emitters should then fall back to whatever index they already hold.
        /// </summary>
        public static bool TryGetIndex(string name, out int comparisonIndex, int number = 0)
        {
            EnsureLoadedOnce();
            comparisonIndex = 0;
            lock (Lock)
            {
                if (_nameToIndex == null) return false;
                string lookup = number == 0 ? name : $"{name}_{number}";
                if (_nameToIndex.TryGetValue(lookup, out int idx))
                {
                    comparisonIndex = idx;
                    return true;
                }

                // Fall back to the base name when a numbered form wasn't registered.
                if (number != 0 && _nameToIndex.TryGetValue(name, out int baseIdx))
                {
                    comparisonIndex = baseIdx;
                    return true;
                }

                return false;
            }
        }

        /// <summary>
        /// WRITE: emit an on-wire <c>FName</c> — the exact inverse of <see cref="ReadFName"/> and
        /// of UE5's generic <c>FName::Serialize</c> (this is NOT <c>ParseStaticName</c>'s channel-
        /// name form; it has no <c>0x2BF</c> cap). When the dictionary is loaded and the index
        /// resolves to a real name, the non-hardcoded <c>FString</c> form is emitted; when it is not
        /// loaded or the index is unknown, the index is emitted as a hardcoded <c>SIP</c> as a
        /// best-effort fallback.
        /// </summary>
        public static void Write(Ue5BitWriter writer, int comparisonIndex, int number = 0)
        {
            if (IsHardcoded(comparisonIndex))
            {
                writer.WriteBit(1);
                writer.WriteSip((ulong)comparisonIndex);
                return;
            }

            string? baseName = null;
            lock (Lock)
            {
                _indexToName?.TryGetValue(comparisonIndex, out baseName);
            }

            if (baseName != null)
            {
                string full = number == 0 ? baseName : $"{baseName}_{number}";
                writer.WriteBit(0);
                writer.WriteFString(full);
                writer.WriteUInt32((uint)number);
                return;
            }

            // Fallback: emit as a hardcoded SIP so SOMETHING goes on the wire.
            writer.WriteBit(1);
            writer.WriteSip((ulong)comparisonIndex);
        }

        /// <summary>
        /// READ (inverse of <see cref="Write"/>): read a generic on-wire <c>FName</c> from a bunch
        /// reader and resolve it to a name. Returns null on malformed input. Unlike
        /// <c>PacketParser.ParseStaticName</c> this has NO <c>0x2BF</c> hardcoded cap, matching the
        /// client's <c>UActorChannel::ReceivedRPC</c> FName read (sub_1637EE0) used for RPC names and
        /// property-replication command FNames on channel 3.
        /// </summary>
        public static string? ReadFName(ref Ue5BitReader reader)
        {
            EnsureLoadedOnce();
            if (reader.RemainingBits < 1) return null;
            int isHardcoded = reader.ReadBit();
            if (isHardcoded != 0)
            {
                ulong? idx = reader.ReadSip();
                if (idx is null) return null;
                return Resolve((int)idx);
            }

            string? name = reader.ReadFString(reader.EffectiveBits);
            if (name == null) return null;
            if (reader.RemainingBits < 32) return null;
            uint num = reader.ReadUInt32();
            if (num != 0) return name + "_" + num;
            return name;
        }

        private static string? ResolvePath(string? explicitPath)
        {
            if (!string.IsNullOrEmpty(explicitPath))
            {
                return File.Exists(explicitPath) ? explicitPath : null;
            }
            
            string? env = Environment.GetEnvironmentVariable(EnvVar);
            if (!string.IsNullOrEmpty(env) && File.Exists(env))
            {
                return env;
            }

            // Exe directory first, then walk up to repo root.
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                string local = Path.Combine(start, FileName);
                if (File.Exists(local)) return local;

                for (DirectoryInfo? dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    string candidate = Path.Combine(dir.FullName, "docs", "reference", FileName);
                    if (File.Exists(candidate)) return candidate;
                }
            }

            return null;
        }
    }
}
