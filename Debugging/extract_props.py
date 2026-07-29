import json

file_path = r'D:\DEV\AOC\AOC-ROTP-CS\IDA\aocplayerstate_repindex_map.json'

with open(file_path, 'r') as f:
    data = json.load(f)

for p in data['properties']:
    print(f"{p['rep_index']}\t{p['name']}")
