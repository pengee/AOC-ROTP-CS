# -*- coding: utf-8 -*-
"""Investigate fixture-join coverage: why only 88 of 362 channels have fixture bunches."""
import json, os
from collections import Counter

schema_dir = r"D:\DEV\AOC\AOC-ROTP-CS\Debugging\output\schema"
with open(os.path.join(schema_dir, "channel_open_schema.json"), encoding="utf-8") as f:
    cos = json.load(f)

# Channels with actor but NO fixture bunch
no_fx = []
with_fx = []
for ch, story in cos.items():
    if story.get("actor_class"):
        if story.get("fixture_bunches"):
            with_fx.append(ch)
        else:
            no_fx.append(ch)

print(f"channels with actor + fixture: {len(with_fx)}")
print(f"channels with actor, NO fixture: {len(no_fx)}")
print(f"first 20 no-fixture channels: {no_fx[:20]}")
print(f"first 20 with-fixture channels: {with_fx[:20]}")

# What are the no-fixture channels' actor classes?
classes = Counter()
for ch in no_fx:
    classes[cos[ch].get("actor_class")] += 1
print(f"\nNo-fixture actor classes (top 15):")
for cls, cnt in classes.most_common(15):
    print(f"  {cls}: {cnt}")
