"""
Schema generator for AOC-ROTP-CS.

Input:  aoc_pc_properties.json produced by Debugging/ida_extract_aocpc_properties.py
Output: PcSchema.Generated.cs with ActorSchema definitions.

This is a prototype generator. It assumes the JSON format produced by the IDA script:
{
  "class": "AoCPlayerController",
  "candidates": [{
    "function": "...",
    "prop_table_ea": "...",
    "prop_count": N,
    "properties": [{
      "index": i,
      "name": "PropertyName",
      "property_flags": "0x...",
      "rep_notify": null,
      "array_dim": 1,
      "struct_ea": "0x..."
    }, ...]
  }]
}

The generator:
1. Filters properties with CPF_Net = 0x40000000 set in property_flags
2. Assigns handles sequentially starting at 1 in the order they appear in the PropPointers table
3. Maps property name to PropType via heuristic based on name suffix / known patterns
4. Emits C# code compatible with PcSchema.Build()

Usage:
  python generate_schema.py --input Debugging/aoc_pc_properties.json --output src/Aoc.GameServer/Protocol/Schema/PcSchema.Generated.cs
"""

import json
import argparse
import re

CPF_NET = 0x40000000
CPF_Net = 0x0000000040000000

PROP_TYPE_MAP = {
    'BoolProperty': 'Bool',
    'IntProperty': 'Int32',
    'Int64Property': 'Int64',
    'FloatProperty': 'Float',
    'DoubleProperty': 'Double',
    'ObjectProperty': 'Object',
    'NameProperty': 'Name',
    'StrProperty': 'FString',
    'ArrayProperty': 'ByteArray',
    'StructProperty': 'Struct',
}

def parse_flags(flag_str):
    if not flag_str:
        return 0
    try:
        return int(flag_str, 16)
    except:
        return 0

def is_net(flags):
    return (flags & CPF_Net) != 0

def infer_prop_type(name, property_class=None):
    # Heuristic fallback based on name
    lname = name.lower()
    if lname.endswith('bool') or lname.startswith('b') and 'b' in lname:
        return 'Bool'
    if 'fvector' in lname or 'location' in lname:
        return 'FVector'
    if 'frotator' in lname or 'rotation' in lname:
        return 'FRotator'
    if 'float' in lname:
        return 'Float'
    if 'int' in lname:
        return 'Int32'
    if 'string' in lname or 'name' in lname:
        return 'FString'
    if 'guid' in lname:
        return 'FGuid'
    return 'ByteArray'

def generate_schema(json_path, output_path, class_name='AoCPlayerController'):
    with open(json_path, 'r', encoding='utf-8') as f:
        data = json.load(f)
    
    props = []
    for cand in data.get('candidates', []):
        for p in cand.get('properties', []):
            name = p.get('name')
            if not name:
                continue
            flags = parse_flags(p.get('property_flags'))
            if not is_net(flags):
                continue
            props.append({
                'name': name,
                'flags': flags,
                'rep_notify': p.get('rep_notify') is not None,
                'array_dim': p.get('array_dim', 1),
            })
    
    # Generate C# code
    lines = []
    lines.append('namespace Aoc.GameServer.Protocol.Schema;')
    lines.append('')
    lines.append('public static partial class PcSchema')
    lines.append('{')
    lines.append('    public static ActorSchema BuildGenerated() => new()')
    lines.append('    {')
    lines.append('        Type = ActorType.PlayerController,')
    lines.append(f'        ClassName = "{class_name}",')
    lines.append('        DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP",')
    lines.append('        ArchetypeNetGuid = 120,')
    lines.append('        LevelNetGuid = 10,')
    lines.append('        RootProperties = [')
    
    handle = 1
    for p in props:
        name = p['name']
        # Sanitize name for C# identifier if needed
        prop_type = infer_prop_type(name)
        rep_notify = p['rep_notify']
        lines.append(f'            Prop({handle}, "{name}", PropType.{prop_type}, {str(rep_notify).lower()}), // flags=0x{p["flags"]:016x}')
        handle += 1
    
    lines.append('        ],')
    lines.append('        Components = []')
    lines.append('    };')
    lines.append('}')
    
    with open(output_path, 'w', encoding='utf-8') as f:
        f.write('\n'.join(lines))
    
    print(f'Generated {output_path} with {handle-1} net properties')

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--input', required=True)
    parser.add_argument('--output', required=True)
    parser.add_argument('--class', dest='class_name', default='AoCPlayerController')
    args = parser.parse_args()
    generate_schema(args.input, args.output, args.class_name)
