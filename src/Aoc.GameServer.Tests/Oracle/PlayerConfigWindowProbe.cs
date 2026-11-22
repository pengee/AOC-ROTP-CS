// G5 (2026-11-21): CAPTURE ORACLES - moved verbatim out of the production assembly
// (src/Aoc.GameServer/Protocol/Emit/*Probe.cs). Reader-side test oracles only: the default live
// path no longer holds or reads any of these bytes (PLAN G5). Same namespace + type names so the
// oracle tests compile unchanged.
// CAPTURED BYTES (round 34, 2026-10-23b) - the genuine's ch3 CONFIG WINDOWS, whole.
// Round 33 shipped only the FINALS and the client disconnected (the window-final-
// without-its-window law, 2026-10-23a); round 34 ships each window COMPLETE:
//   WINDOW A (the quest/objectives): [seq 960 pInit 1009b WITH EXPORTS][961-963 conts
//     7616b each][964 final 2985b] - NarrativeQuestInstance + the 32-entry
//     ObjectiveMarkerItem (fa_expected_model.json).
//   WINDOW B (the progression): [seq 993 pInit 1449b WITH EXPORTS][994-995 conts
//     7616b each][996 final 6590b] - the 22-entry FDesignDataObjectId map + THE
//     PURCHASED SKILL RANKS. NOTE: window B references the GENUINE pawn guid
//     (10341538/60/1860730596) four times (993's export section + 994 x3) - the emitter
//     remaps it to the session's pawn (the PcPostInitWindowEmitter.RemapPawnGuid form).
// The genuine's fragment seqs are informational; the emitter re-sequences with the
// session's consecutive ch3 chSeqs. Header flags verbatim from the fixture's framing
// walker (incl. the pInits' HasExports bits - the export sections ride in the content).
namespace Aoc.GameServer.Protocol.Emit;

public static class PlayerConfigWindowProbe
{
    public const uint Channel = 3;

    public sealed record Fragment(int ChSeq, bool Reliable, bool Open, bool Close,
        bool Partial, bool PartialInitial, bool PartialFinal, bool HasExports,
        int ContentBits, byte[] Content);

    // 9 fragments: window A (960-964), then window B (993-996), in send order.
    public static readonly Fragment[] Fragments =
    [
        new(960, true, false, false, true, true, false, true, 1009,
            Convert.FromBase64String(
                "BAAAADyZOwEAAAAAeAAAAMj90N0ONJk7AQAAAAB4AAAAyP3Q3QwuAAAAourK5uiG3tzm6trK5Ibe2uDe3Mrc6ACgImgBQJk7AQAAAAB4AAAAyP" +
                        "3Q3Q40mTsBAAAAAHgAAADI/dDdDB4AAACMqKqKQIbe2uDe3Mrc6AAisJllAA==")),
        new(961, true, false, false, true, false, false, false, 7616,
            Convert.FromBase64String(
                "vzEwywIAAAAAAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAA" +
                        "AAAgAAAAIAAAACAAAAAgAAAAIAAAAA8GTuBAAAAADgAQAAIPdDdzvVJyAXWAMAAAAAAAAAAAAAAAIAAAACAAAAAAAAAAAAAABqUaeDcYSfSAIA" +
                        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAQAKAH9F2NVgTjOPVWx+oX0ljq/" +
                        "DAWsZEegoVAAAAAAAA/C8AQBAUB9YWwByd6ETpt/7SSzuiAwAsoEykp1ABAAAAAADA/wIABEG5xJggCZKABvCsNaO4if5vAIADykR6ChUAAAAA" +
                        "AAD8LwBAEOCb6UwaGWHqbYQTYjqSFhkLAOChTKSnUAEAAAAAAMD/AgAEwTAthWwgENrhZez9oS9rK8YAwB7KRHoKFQAAAAAAAPwvAEAQBIbKG1" +
                        "k/RYOjxv2HjjqFPr0CbJdRpKdQuYy6FW/dsQUBAARBx16YzGnRTgXVUgJhOW3GbO9A3cVEegqVy6hb8dYdWxAAQBD4jjDv2gYpiKrZlC+2yQpd" +
                        "ugLAkFGkp1C5jLoVb92xBQEABEFk8cHtRNKDOyO0NW0PYiBs8EBaxkR6ChUAAAAAAAD8LwBAELiMuhVv3bEFAQAAAAAAAAAAAAAAFAAAABAAYM" +
                        "AJdzyFikEAAAAAAAAAAAAAAAAAAGDWXk3n5SnvH70ti/cymEAdcB32vbrNGwEAAAAAAAAAAAAAAAAAAADArL2azstT3j96WxbvZTCBOuA67Ht1" +
                        "mzcCAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAcAgAAAAAAAAQAAAAoGe11RQtBgDw2jeN16IjKYUzAA" +
                        "AAAAAAEAAAAIABUIhYkp5CNQmv//0PyESSAoASIVeeQkUQAAAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAFA5YWZgX4L2Pg33LL0zJ9rj" +
                        "HfikmEhPoZoB3SAAAAAAAAAAAAAAACAAAAABAAAA7e8FTeZIKJbeu8OcAv1sKUsAKTLt6ClUFdcLmsZAYMHn5TuTE9OW9QAAAgAAAO3vBU3mSC" +
                        "iW3rvDnAL9bClOAF477egpVHl9Y9VWTseme5sLsoKtE50AAAMAAADt7wVN5g==")),
        new(962, true, false, false, true, false, false, false, 7616,
            Convert.FromBase64String(
                "SCiW3rvDnAL9bClRABw87egpVPAvWFiUTashV7QrsuR/7J0AAAQAAADt7wVN5kgolt67w5wC/WwpVADEPO3oKVSby9lPvUDgkhY9pbJoKoWhAA" +
                        "AFAAAA7e8FTeZIKJbeu8OcAv1sKVcA4j3t6ClUKNKoclNPl/Hc4cmPu1UURgAABgAAAO3vBU3mSCiW3rvDnAL9bClaAFE/7egpVCdjWBKvSzcJ" +
                        "n8quoEsIQSIAAAcAAADt7wVN5kgolt67w5wC/WwpXQBkQe3oKVT/ouyw8Etxcb9DJ7y2xGbTAAAIAAAA7e8FTeZIKJbeu8OcAv1sKWAAFkLt6C" +
                        "lUPOT1hzhOasGHZi2WlYP/CQAACQAAAK2fn8ZBT3/OGSSIm2LNnDm7A8xZG+kpVFwTzaN9RZCZQk68rvoB0GcAAAoAAACtn5/GQU9/zhkkiJti" +
                        "zZw5/wILYBzpKVRiua4qykMCMXt6VpdZcsifAAALAAAArZ+fxkFPf84ZJIibYs2cOQADEmAc6SlUdJwWkK1H3xS9Olez0JRLzAAADAAAAK2fn8" +
                        "ZBT3/OGSSIm2LNnDkBAxRgHOkpVOQ+zw6AT/e4FeE3iJRPk1EAAA0AAACtn5/GQU9/zhkkiJtizZw5AgMVYBzpKVTfprzhx0A5jti8Fq7PahhY" +
                        "AAAOAAAArZ+fxkFPf84ZJIibYs2cOQMDF2Ac6SlUoVy/Ws1E3Z46aD2rhZKB9wAADwAAAK2fn8ZBT3/OGSSIm2LNnDkEAxlgHOkpVC30XXVxTZ" +
                        "Ftr6Nauv2iDBwAABAAAACtn5/GQU9/zhkkiJtizZw5BgMdYBzpKVQzxvN9NENFQRREUI2nT92pAAARAAAAOShqVDVMLMTczGiZJlK+kE0AbzLt" +
                        "6ClUjJnmLA1OqjMDGjasHAvj8wAAEgAAAM+iDNXVT+lbUA6QkxjPRu9QAJU77egpVIEm4B/zTTN0rMw/j3Sf5l0AABMAAABjL7fjTkH+ruXkzb" +
                        "XV9FUsUwBFPO3oKVQj05ekzkA+KB8cVKcTb84zAAAUAAAAkTRS/kZDfB95+fyQ6KaOuFYAED3t6ClUivj+qlNF/zgqR7em9dNQewAAFQAAANAP" +
                        "20r/T2meCD8ekPuyVHxZAB8+7egpVLPoto+kSnjJvIjEiNoX5IgAABYAAAD76x3rz03VFGV21LNBHjk6XACeP+3oKVSHkFkznUDxocYbRJvkns" +
                        "COAAAXAAAAbjV8GoRPc8xPxCKNX5hSvV8Al0Ht6ClUqrGAdvxJsLxPRUSHmQ==")),
        new(963, true, false, false, true, false, false, false, 7616,
            Convert.FromBase64String(
                "UPSjAAAYAAAARQP8Zd1KmZD7TROWjl4TkmIAY0Lt6ClU+PCnDTlInxjNnp2AMSdj2wAAGQAAAG12QD6qQzqo8u3ntj6z9UecFl+wHekpVFAM6h" +
                        "fnS/maieHppwAotIMAABoAAAC2OZl9IUc73XIJd4014AiTtxZ7sB3pKVSMsadrrks3dJr2JbnyOtPJAAAbAAAAxKIK2ytIwuS5YCyCzVVYRPQW" +
                        "uLAd6SlUZUAZl+JFDSV0biCbuwRCjQAAHAAAAAGQ26tUR4SzHOqRo0ftXxr9FsCwHekpVP9bYpDeRZhpHFhkmqGfxc8AAB0AAAC0Q79gekfPQY" +
                        "JlSKwFtsv6BhfLsB3pKVRJLbfMYkX4cfMvE61Pz4mRAAAeAAAAg0mVoMZNArtbb/Sxkp6hHg4X0rAd6SlU5iQThUNOXOwvOEGQ8jJvyAAAHwAA" +
                        "ACp4c780SQ/q7e16h1obr/MWF9mwHekpVARU5tcLRJ9aMY4AitWun3EAACAAAACMncITgUAZR3jzpo5WcUWzJRfnsB3pKVQ8/dFoMELh7RJp0o" +
                        "r0DGS+AAA0jHYAAAAAAAAAAAAAACAAAAAgAAAAYAgAAKDG4u3NEmuKFQAAAMA1gP0lOEjsOwAAAMAaVvPu4qY1EwAAAEBp+RGiEDzNBQAAAKAS" +
                        "diOSAuOCEAAAAOBjC8ILjHW/HAAAAGABPIaa4KknFwAAACDGjB0sy3iQCwAAACCcZQGVpKO7KgAAAABLyi8UFSjmDQAAAEBKkW0eakEdCAAAAA" +
                        "Ax83rQ+iWrHAAAAIDMZF9/mdg/GgAAAEDK64WsaGMZAwAAAIDfa1VmChWyEQAAAKB/bSlFE1g2IwAAAKDoKG3qMMvlGwAAAMCg7eMgv8s5CwAA" +
                        "AGA7qphCCPeSDQAAAGDJM14/M0IBEwAAAAAP2yK+pVFoHAAAAEDF7y5ob6aZEQAAAMCUkvBGfRMOJQAAACCkUpM5GftkBQAAAGDs8xZO/AAcGA" +
                        "AAAKA6BKKqT+ezEwAAAEBcx+pvvPe8BwAAAAB4pHQotM5LGgAAACBJxTSEqvuHCAAAAMA++28MEX5vOgAAAMD0yb5DMl6rCgAAAODfD9MUJNb8" +
                        "EAAAAMAPifeoxyv4CAAAAABj9YrY1Hv1HAAAAMAdFmpUM8a2GgAAAABPaOJNpAGDFAAAAABqTcpI9GTiLgAAAKD0v6dssR/wGQAAAODplkQVW5" +
                        "lDFQAAAGB1/TYyFSQwGwAAAICgeriAQOb4NgAAACBEPqDVC+ukGwAAAEB2Cw==")),
        new(964, true, false, false, true, false, true, false, 2985,
            Convert.FromBase64String(
                "5r+yb4cEAAAAgHni1/93xXUSAAAAQB8Q/MpIFiQDAAAAwFEKNKPqQbwxAAAAwHWxZeucjbgYAAAAIB9lB693hnUuAAAA4Djo484lKcwOAAAAwK" +
                        "tGgtHxEDUUAAAA4J4xiFwNhCk9AAAAANI30mbt85MYAAAAAC7gPGTNLTQhAAAAQP6xPyBaLTIbAAAAILhvlzzPZCgvAAAAYNWXtcOqoXUWAAAA" +
                        "AE+vhpqfRiMFAAAAwFhIBa0vcj0wAAAAQBv139UM0KUNAAAAQK6fOJ/qMXcuAAAAgIz0DTHjwP8SAAAAoKNZiDMJIrgPAAAAAIq2bbee5SsFAA" +
                        "AAIGvsOLMPZK4PAAAAQE2LkBZ4kE8nAAAAAIc0YOKyOrMNAAAAoAl0siTrLLAZAAAAQOWEmYF9Cdr7NNyz9M6caC9Q5k4AAAAAAB4AAAByP3S3" +
                        "kwQMCAAEngDOFy/RU6gIUgAGCi/RU6gMAABeUZvNU6gQBgDG4FPNU6gAAAA=")),
        new(993, true, false, false, true, true, false, true, 1449,
            Convert.FromBase64String(
                "BgAAAGyZOwEAAAAAeAAAAMj90N0ORJk7AQAAAAB4AAAAyP3Q3QwkAAAAht7Y2NLm0t7chvLY0tzIyuQAXibtcJWZOwEAAAAAeAAAAMj90N0ONJ" +
                        "k7AQAAAAB4AAAAyP3Q3QwUAAAAsKCo5MLG1srkAKLT7AY8mTsBAAAAAHgAAADI/dDdDjSZOwEAAAAAeAAAAMj90N0MLgAAAKLqyuboht7c5ura" +
                        "yuSG3trg3tzK3OgAoCJoAQA=")),
        new(994, true, false, false, true, false, false, false, 7616,
            Convert.FromBase64String(
                "91uQEGXuBAAAAADgAQAAIPdDd7NAkpGRcdgydwIAAAAA8AAAAJD7obuhiDJ3AgAAAADwAAAAkPuhu4mJMncCAAAAAPAAAACQ+6G7mWUAAAAAAQ" +
                        "AAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAA" +
                        "AQAAAAEAAAABAAAAagsAAABSYW5kb21DaGFyAAAoM3cCAAAAAPAAAACQ+6G7PeeTAYEBAAAAAAAAAAAAAAAAAAAAfZDKAgAAAAAAAAAAAABgAQ" +
                        "AAEAAAAIBnBcEWLQYA8No3jdeiIykVAM8KdpdhDABAAAAAQNAq/LlxDADgtW8ar0VHUioAnhXsLsMYAMAAAABAoFX4c+MYAMBr3zRei46kVAA8" +
                        "K9hdhjEAAAIAAABAq/DnxjEAgNe+abwWHUmpAHhWsLsMYwAABQAAAH9W4c+NYwAAr33TeC06klIB8KxgdxnGAAAMAAAA/KzCnxvHAABe+6bxWn" +
                        "QkpQLgWcHuMowBABwAAAD0WYU/N44BALz2TeO16EhKBcCzgt1lGAMAQAAAAOCzCn9uHAMAeO2bxmvRkZQKgGcFu8swBgCQAAAAMGiVD904BgDw" +
                        "2jeN16IjKRUAzwp2l2EMAEABAACA0CofunEMAOC1bxqvRUdSKgCeFewuwxgAwAIAAEChVT504xgAwGvfNF6LjqRUADwr2F2GMQAABgAAAEOrfO" +
                        "jGMQCA175pvBYdSakAeFawuwxjAAANAAAAh1b50I1jAACvfdN4LTqSUgHwrGB3GcYAABwAAAAQrfKhG8cAAF77pvFadCSlAuBZwe4yjAEAPAAA" +
                        "ACRa5UM3jgEAvPZN47XoSEoFwLOC3WUYAwCAAAAAULTKh24cAwB47ZvGa9GRlAqAZwW7yzAGABABAACwaJUP3TgGAPDaN43XoiMpFQDPCnaXYQ" +
                        "wAQAIAACDP6um5cQwA4LVvGq9FR1IqAJ4V7C7DGADABAAAAJ7VJ5HYGADAa980XouOpFQAPCvYXYYxAAAKAACAPavQ58YxAIDXvmm8Fh1JqQB4" +
                        "VrC7DGMAABUAAAB4Vu7OjWMAAK9903gtOpJSAfCsYHcZxgAALAAAAPSsBJ8bxwAAXvum8Vp0JKUC4FnB7jKMAQB4DCUDAAAAAAAAAAAAAIABAA" +
                        "BAAAAAAKFK1PYveQqVqUk3s86TCEGAAIACAG0Bw/IUKvaswgb3s6OhAAIAAA==")),
        new(995, true, false, false, true, false, false, false, 7616,
            Convert.FromBase64String(
                "AAAA1aOB5ClUpibdzDpPIgQBAgAMAH78x81TqNizChvcz46GAgwAAAAAACAWtZSnUJmadDPrPIkQBAgAeABIAyA3T6FizypscD87GgpAAAAAEA" +
                        "DQWdRSnkJlatLNrPMkQhAgAIABAASA3DyFij2rsMH97GgoQAEAAIAAwIFRS3kKlalJN7POkwhBgAGABIDr/3HzFCr2rMIG97OjoQANAOSRvecp" +
                        "VOxZhQ3uZ0dDAQ4AhgbYz1Oo2LMKG9zPjoYCGAAAAAwATBi1lKdQmZp0M+s8iRAEGAAYAAiEjS9PoWLPKmxwPzsaCjAAwNY/bp5CxZ5V2OB+dj" +
                        "QUQCOhnNUcPYWKPauwwf3saCgAnsydAAAAAAA8AAAA5H7obld0Z0A3EAAAAAgAAAAAAAAACAAAQAAAAAAAAAAAAAAAAAAAAAAAAADAEkCKTDt6" +
                        "ClXF9YKmMRBY8Hn5zuTEtGU9AIAAAAAAAAAAAAAAAAAAAAAAAAAAgBOA1047egpVXt9YtZXTsene5oKsYOtEJwDAAAAAAAAAAAAAAAAAAAAAAA" +
                        "AAAEAUAAdPO3oKFfwLFhZl02rIFe2KLPkfeycAAAEAAAAAAAAAAAAAAAAAAAAAAAAAFQAxTzt6CtXmcvZTLxC4pEVPqSyaSmEoAEABAAAAAAAA" +
                        "AAAAAAAAAAAAAAAAwBWAeE87egoVijSq3NTTZTx3ePLjbhWFEQCAAQAAAAAAAAAAAAAAAAAAAAAAAIAWQNRPO3oK1ckYlsTr0k3Cp7Ir6BJCkA" +
                        "gAwAEAAAAAAAAAAAAAAAAAAAAAAABAFwBZUDt6CtW/KDss/FJc3O/QCa8tsdk0AAACAAAAAAAAAAAAAAAAAAAAAAAAABiAhVA7egoVD3n9IY6T" +
                        "WvChWYtl5eB/AgBAAgAAAAAAAAAAAAAAAAAAAAAAAMDuAHPWRnoKFddE82hfEWSmkBOvq34A9BkAgAIAAAAAAAAAAAAAAAAAAAAAAADAv8ACGE" +
                        "d6CpVYrquK8pBAzJ6e1WWWHPInAMACAAAAAAAAAAAAAAAAAAAAAAAAAMCABBhHegoVHacFZOvRN0WvztUsNOUSMwAAAwAAAAAAAAAAAAAAAAAA" +
                        "AAAAAEDAAAUYR3oKFbnPswPg0z1uRfgNIuXTZBQAQAMAAAAAAAAAAAAAAAAAAAAAAACAwEAFGEd6CtW3KW/4MVCOIzavheuzGgYWAIADAAAAAA" +
                        "AAAAAAAAAAAAAAAAAAwMDABRhHegpVKNevVjNRt6cOWs9qoWTgPQDAAwAAAA==")),
        new(996, true, false, false, true, false, true, false, 6590,
            Convert.FromBase64String(
                "AAAAAAAAAAAAAAAAAAAAAMFABhhHegpVC31XXVxTZNvrqJZuvygDBwAABAAAAAAAAAAAAAAAAAAAAAAAAIDBQAcYR3oK1YzxfB/NUFEQBRFU4+" +
                        "lTdyoAQAQAAAAAAAAAAAAAAAAAAAAAAABAE8CbTDt6ChVjpjlLg5PqzICGDSvHwvg8AIAEAAAAAAAAAAAAAAAAAAAAAAAAABRA5U47egpVoAn4" +
                        "x3zTDB0r888j3ad5FwDABAAAAAAAAAAAAAAAAAAAAAAAAMAUQBFPO3oK1cj0JakzkA/KBwfV6cSb8wwAAAUAAAAAAAAAAAAAAAAAAAAAAACAFQ" +
                        "BETzt6CpUivr/qVNE/jsrRrWn9NNQeAEAFAAAAAAAAAAAAAAAAAAAAAAAAQBbAh087egrVLLrtI6kSXjIvIjGi9gU5IgCABQAAAAAAAAAAAAAA" +
                        "AAAAAAAAAAAXgOdPO3oK1SFk1kwnUHyo8QbRJrknsCMAwAUAAAAAAAAAAAAAAAAAAAAAAADAF8BlUDt6CpVqLKAdfxIs71MR0WEmFP0oAAAGAA" +
                        "AAAAAAAAAAAAAAAAAAAAAAgBjAmFA7egoVPvxpQw7SJ0azZydgzMnYNgBABgAAAAAAAAAAAAAAAAAAAAAAAACnxRdsR3oKFRSD+sX5Ur5mYnj6" +
                        "KQAK7SAAgAYAAAAAAAAAAAAAAAAAAAAAAADArcUebEd6ChVj7Oma69INnaZ9Sa68znQyAMAGAAAAAAAAAAAAAAAAAAAAAAAAAL0FLmxHegpVGV" +
                        "DGpXhRQwmdG8jmLoFQIwAABwAAAAAAAAAAAAAAAAAAAAAAAEC/BTBsR3oK1f+WGKR3EWYaBxaZZuhn8TMAQAcAAAAAAAAAAAAAAAAAAAAAAACA" +
                        "wcUybEd6ClVSyy2zWBF+3PzLROvTc2IkAIAHAAAAAAAAAAAAAAAAAAAAAAAAgMOFNGxHegqVOclE4ZATF/sLThCkvMwbMgDABwAAAAAAAAAAAA" +
                        "AAAAAAAAAAAIDFRTZsR3oKFQGV+fUC0adWjCOAYrXrZxwAAAgAAAAAAAAAAAAAAAAAAAAAAABAycU5bEd6ChVPfzQajFB4u0SatCI9A5kvAAA=")),    ];
}
