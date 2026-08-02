"""
AOC Client Log Analyzer — Phases 1-15
======================================
Extracts from the trimmed AOC.log:
  Phase 1:  Channel Lifecycle Map
  Phase 2:  NetGUID Registration Timeline
  Phase 3:  Sub-Object Instantiation Map
  Phase 4:  Array Replication Map (FastArrayDeltaSerialize)
  Phase 5:  Client RPC Map (consolidated)
  Phase 6:  Partial Bunch Lifecycle Map
  Phase 7:  Packet Flow Map (raw receives, ACKs, sends)
  Phase 8:  GUID Reference & Sub-Object Lifecycle (LogNetCore + LogNetSubObject)
  Phase 9:  Unreliable Bunch tracking
  Phase 10: Actor replication events
  Phase 11: Channel open/close events
  Phase 12: Raw packet flow extension (raw receives, client sends, ordering issues)
  Phase 13: PackageMap serialization (SerializeObject, SerializeNewActor, checksums)
  Phase 14: Array replication delta (Changed, Deleting, implicit deletes)
  Phase 15: Level lifecycle events

Usage:
  python log_analyzer.py <path-to-AOC.log> [output-dir]

Outputs (JSON):
  channel_lifecycle.json         — Per-channel ordered event timeline
  netguid_timeline.json          — Ordered NetGUID registrations with anchors
  subobject_instantiation.json   — Per-actor sub-object instantiations
  array_replication.json         — Per-property delta operations (FADS)
  client_rpc.json                — Consolidated client-to-server RPC list
  partial_bunch_lifecycle.json   — Per-channel partial bunch receive/merge/complete
  packet_flow.json               — Raw packet receives, ACKs, sends with sizes
  guid_references.json           — GUID reference updates and removals
  subobject_lifecycle.json       — Sub-object add/remove (post-instantiation)
  unreliable_bunch.json          — Unreliable bunch sizes per channel
  actor_replication.json         — Actor replication events with paths
  channel_open_close.json        — Channel open completion + close events
  raw_packet_flow.json           — Raw socket receives, client sends, ordering issues
  packagemap_serialization.json  — SerializeObject, SerializeNewActor, checksums
  array_delta_events.json        — Array Changed, Deleting, implicit delete events
  level_lifecycle.json           — Level load/teardown/cleanup events
"""

import json
import re
import sys
import os
from dataclasses import dataclass, field, asdict
from typing import Optional


# ---------------------------------------------------------------------------
# Data models
# ---------------------------------------------------------------------------

@dataclass
class Anchor:
    """The anchor point for a log event: (ChIndex, ChSeq, PacketId)."""
    ch_index: Optional[int] = None
    ch_seq: Optional[int] = None
    packet_id: Optional[int] = None
    frame: Optional[int] = None
    timestamp: Optional[str] = None

    @classmethod
    def from_channel_line(cls, ch: int, seq: int, packet_id: int, frame: int, ts: str):
        return cls(ch_index=ch, ch_seq=seq, packet_id=packet_id, frame=frame, timestamp=ts)

    def to_dict(self):
        return {k: v for k, v in asdict(self).items() if v is not None}


@dataclass
class ChannelLifecycle:
    index: int
    type: Optional[str] = None
    actor_path: Optional[str] = None
    actor_class: Optional[str] = None
    replicator_addr: Optional[str] = None
    replicator_class: Optional[str] = None
    net_guid: Optional[str] = None
    events: list = field(default_factory=list)
    bunch_sizes: list = field(default_factory=list)
    rpcs: list = field(default_factory=list)
    destroyed: bool = False
    destroy_reason: Optional[str] = None
    first_anchor: Optional[dict] = None
    last_anchor: Optional[dict] = None

    def to_dict(self):
        d = asdict(self)
        d.pop('events', None)
        d.pop('bunch_sizes', None)
        d.pop('rpcs', None)
        d['events'] = self.events
        d['bunch_sizes'] = self.bunch_sizes
        d['rpcs'] = self.rpcs
        return d


@dataclass
class NetGUIDRegistration:
    order: int
    anchor: dict
    net_guid_value: Optional[str] = None
    path_name: Optional[str] = None
    outer_guid: Optional[str] = None
    server_id: Optional[int] = None
    randomizer: Optional[int] = None
    object_id: Optional[int] = None
    load_result: Optional[str] = None  # "NULL", "invalid", or None
    netguids_only: bool = False
    netguids_only_bunch_count: Optional[int] = None
    message: Optional[str] = None

    def to_dict(self):
        return {k: v for k, v in asdict(self).items() if v is not None}


@dataclass
class SubObjectInstantiation:
    actor_path: str
    actor_class: str
    sub_object_class: str
    outer: str
    anchor: dict
    channel_index: int
    ch_seq: int
    packet_id: int

    def to_dict(self):
        return {k: v for k, v in asdict(self).items()}


# --- Phase 4: Array Replication ---

@dataclass
class ArrayReplicationEvent:
    """One event in a FastArrayDeltaSerialize stream."""
    property_type: str          # e.g. "StatInt32InstRep"
    direction: str              # "Reading" or "Writing"
    event_type: str             # "header", "num_changed", "new_element", "received"
    element_id: Optional[int] = None
    num_changed: Optional[int] = None
    num_deletes: Optional[int] = None
    element_count: Optional[int] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 5: Client RPC (standalone consolidated list) ---

@dataclass
class ClientRPC:
    actor_class: str
    actor_path: str
    rpc_name: str
    payload_size: str
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        return {k: v for k, v in asdict(self).items() if v != {}}


# --- Phase 6: Partial Bunch Lifecycle ---

@dataclass
class PartialBunchEvent:
    """One event in a partial bunch lifecycle."""
    channel_index: int
    ch_seq: int
    event_type: str             # "receive", "merge", "complete", "incomplete"
    packet_id: Optional[int] = None
    bits: Optional[int] = None
    num_bytes_left: Optional[int] = None
    reliable: Optional[int] = None
    crc: Optional[str] = None
    netguids_only: bool = False
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {} and v != False}


# --- Phase 7: Packet Flow ---

@dataclass
class PacketFlowEvent:
    """Raw packet receive, ACK, or send."""
    event_type: str             # "recv_raw", "recv_ack", "send_raw"
    size_bytes: Optional[int] = None
    ch_index: Optional[int] = None
    ch_seq: Optional[int] = None
    packet_id: Optional[int] = None
    bits: Optional[int] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 8: GUID References & Sub-Object Lifecycle ---

@dataclass
class GUIDReferenceEvent:
    """GUID reference update or removal."""
    event_type: str             # "update" or "remove"
    object_id: int
    server_id: int
    randomizer: int
    prop_name: str
    obj_name: str
    offset: int
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


@dataclass
class SubObjectLifecycleEvent:
    """Sub-object add or remove (post-instantiation)."""
    event_type: str             # "add" or "remove"
    actor_name: str
    actor_addr: str
    sub_object_name: str
    sub_object_addr: str
    condition: Optional[str] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 9: Unreliable Bunch ---

@dataclass
class UnreliableBunchEvent:
    """Unreliable bunch event."""
    channel_index: int
    size_header: str
    size_content: str
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 10: Actor Replication ---

@dataclass
class ActorReplicationEvent:
    """Actor replication event."""
    actor_class: str
    actor_path: str
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 11: Channel Open/Close ---

@dataclass
class ChannelOpenCloseEvent:
    """Channel open completion or close event."""
    event_type: str             # "open_complete" or "close"
    channel_index: int
    reason: Optional[str] = None
    open_packet_first: Optional[int] = None
    open_packet_last: Optional[int] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 12: Raw Packet Flow ---

@dataclass
class RawPacketReceive:
    """Raw socket receive event."""
    size_bytes: int
    timestamp: Optional[str] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


@dataclass
class ClientSendEvent:
    """Client-to-server send event."""
    channel_index: int
    seq: int
    packet_id: int
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


@dataclass
class PacketOrderingIssue:
    """Outdated bunch received (packet ordering issue)."""
    channel_index: int
    current_sequence: int
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 13: PackageMap Serialization ---

@dataclass
class SerializeObjectEvent:
    """SerializeObject event."""
    serialized_path: str        # Full path or "NULL"
    object_id: Optional[int] = None
    server_id: Optional[int] = None
    randomizer: Optional[int] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


@dataclass
class SerializeNewActorEvent:
    """SerializeNewActor START/END event."""
    event_type: str             # "start" or "end"
    actor_name: Optional[str] = None
    bit_pos: Optional[int] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


@dataclass
class NetworkChecksum:
    """Network checksum for asset path."""
    path: str
    checksum: int
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 14: Array Delta Events ---

@dataclass
class ArrayChangedEvent:
    """Array element value change."""
    element_id: int
    index: int
    property_type: Optional[str] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


@dataclass
class ArrayDeletingEvent:
    """Array element deletion."""
    element_id: int
    property_type: Optional[str] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


@dataclass
class ArrayImplicitDeleteEvent:
    """Implicit array element deletion on key change."""
    element_id: int
    most_recent_key: int
    current_payload: Optional[str] = None
    property_type: Optional[str] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# --- Phase 15: Level Lifecycle ---

@dataclass
class LevelLifecycleEvent:
    """Level load/teardown/cleanup event."""
    event_type: str             # "teardown", "cleanup", "load"
    level_name: str
    details: Optional[str] = None
    anchor: dict = field(default_factory=dict)

    def to_dict(self):
        d = asdict(self)
        return {k: v for k, v in d.items() if v is not None and v != {}}


# ---------------------------------------------------------------------------
# Regex patterns
# ---------------------------------------------------------------------------

# Anchor lines: "Received: Channel[0]. Seq 954. PacketId: 14265"
ANCHOR_RE = re.compile(r'Received:\s+Channel\[(\d+)\]\.\s+Seq\s+(\d+)\.\s+PacketId:\s+(\d+)')

# Channel creation: "Created channel 0 of type Control"
CREATED_CHANNEL_RE = re.compile(r'Created channel (\d+) of type (\S+)')

# Bunch Create: "Bunch Create 3: ChName Actor, ChSequence: 954, bReliable: 1, bPartial: 1, bPartialInitial: 1, bPartialFinal: 0"
BUNCH_CREATE_RE = re.compile(r'Bunch Create (\d+):\s+ChName\s+(\S+),\s+ChSequence:\s+(\d+),\s+(.*)')

# SetChannelActor: "SetChannelActor (ChIndex: 3): Actor: AoCPlayerControllerBP_C /path/to/actor | NetGUID: ..."
SET_CHANNEL_ACTOR_RE = re.compile(r'SetChannelActor\s+\(ChIndex:\s*(\d+)\):\s+Actor:\s+(\S+)\s+(\S+)')

# CreateReplicator: "CreateReplicator - creating new replicator for (0x0000017BBD2B0040) AoCPlayerControllerBP_C_2147478917 - Replicator (0x0000017D26693400)"
CREATE_REPLICATOR_RE = re.compile(r'CreateReplicator\s+-\s+creating new replicator for\s+\((0x[0-9A-F]+)\)\s+(\S+)\s+-\s+Replicator\s+\((0x[0-9A-F]+)\)')

# Reliable Bunch: "Reliable Bunch, Channel 0 Sequence 954: Size 7.0+14.0"
RELIABLE_BUNCH_RE = re.compile(r'Reliable Bunch,\s+Channel\s+(\d+)\s+Sequence\s+(\d+):\s+Size\s+([\d.]+)\+([\d.]+)')

# bOpen Bunch: "bOpen Bunch, Channel 3 Sequence 954: Size 6.4+443.1"
BOPEN_BUNCH_RE = re.compile(r'bOpen Bunch,\s+Channel\s+(\d+)\s+Sequence\s+(\d+):\s+Size\s+([\d.]+)\+([\d.]+)')

# NetGUIDs-only: "Received New partial bunch. It only contained NetGUIDs. Channel: 3 ChSequence: 954. NumBits Total: 0. NumBytes Left: 0. Rel: 1 CRC 0x0"
NETGUIDS_ONLY_RE = re.compile(r'It only contained NetGUIDs\. Channel:\s*(\d+)\s+ChSequence:\s*(\d+)')

# ReadContentBlockHeader: "UActorChannel::ReadContentBlockHeader: Instantiating sub-object. Class: GlobalGMCommands, Actor: AoCPlayerControllerBP_C_2147478917, Outer: AoCPlayerControllerBP_C_2147478917"
CONTENT_BLOCK_RE = re.compile(r'ReadContentBlockHeader:\s+Instantiating sub-object\. Class:\s+(\S+),\s+Actor:\s+(\S+),\s+Outer:\s+(\S+)')

# Sent RPC: "Sent RPC: AoCPlayerControllerBP_C /path/to/actor::ServerUpdateMultipleLevelsVisibility [1092.5 bytes]"
SENT_RPC_RE = re.compile(r'Sent RPC:\s+(\S+)\s+(\S+)::(\S+)\s+\[([\d.]+)\s+bytes\]')

# Destroyed channel: "UActorChannel::CleanUp (ChIndex: 173): Despawning_Interactable_Sparkly_ANV_FTUE_DiscardedWeapon17_C ..."
DESTROYED_CHANNEL_RE = re.compile(r'CleanUp\s+\(ChIndex:\s*(\d+)\):')

# --- LogNetPackageMap patterns ---

# ReceiveNetGUIDBunch: "UPackageMapClient::ReceiveNetGUIDBunch 3 NetGUIDs. PacketId 14289. ChSequence 954. ChIndex 3"
RECEIVE_GUID_BUNCH_RE = re.compile(r'ReceiveNetGUIDBunch\s+(\d+)\s+NetGUIDs\.\s+PacketId\s+(\d+)\.\s+ChSequence\s+(\d+)\.\s+ChIndex\s+(\d+)')

# InternalLoadObject: "InternalLoadObject loaded NULL from NetGUID <ObjectId: 3503756484819958835 | ServerId: 0 | Randomizer: 0>"
LOAD_OBJECT_RE = re.compile(r'InternalLoadObject\s+(loaded NULL|failed because NetGUID was invalid)\s+from\s+NetGUID\s+<ObjectId:\s*(\d+)\s*\|\s*ServerId:\s*(\d+)\s*\|\s*Randomizer:\s*(\d+)>')

# RegisterNetGUIDFromPath_Client: "RegisterNetGUIDFromPath_Client: NetGUID: ObjectId: 4074085207143396457 | ServerId: 0 | Randomizer: 0, PathName: /Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP, OuterGUID: ObjectId: 0 | ServerId: 0 | Randomizer: 0"
REGISTER_GUID_RE = re.compile(
    r'RegisterNetGUIDFromPath_Client:\s+NetGUID:\s+ObjectId:\s*(\d+)\s*\|\s*ServerId:\s*(\d+)\s*\|\s*Randomizer:\s*(\d+),\s+PathName:\s*(\S+),\s+OuterGUID:\s+ObjectId:\s*(\d+)\s*\|\s*ServerId:\s*(\d+)\s*\|\s*Randomizer:\s*(\d+)'
)

# It only contained NetGUIDs (in PackageMap lines): "Received New partial bunch. It only contained NetGUIDs. Channel: 3 ChSequence: 954. NumBits Total: 0. NumBytes Left: 0. Rel: 1 CRC 0x0"
# This is handled by NETGUIDS_ONLY_RE above (same message pattern, different category)

# --- Phase 4: Array Replication (LogNetFastTArray) ---

# FastArrayDeltaSerialize: "FastArrayDeltaSerialize for StatInt32InstRep. StatInt32InstRep. Reading"
FADS_HEADER_RE = re.compile(r'FastArrayDeltaSerialize for\s+(\S+)\.\s+(\S+)\.\s+(Reading|Writing|GatherGuidReferences)')

# Read NumChanged: "Read NumChanged: 9 NumDeletes: 0."
FADS_NUMCHANGED_RE = re.compile(r'Read NumChanged:\s+(\d+)\s+NumDeletes:\s+(\d+)\.')

# New Element: "New. ID: 17. New Element!"
FADS_NEWELEMENT_RE = re.compile(r'New\.\s+ID:\s+(\d+)\.\s+New Element!')

# Received array: "Received [31/0]."
FADS_RECEIVED_RE = re.compile(r'Received\s+\[(\d+)/(\d+)\]\.')

# --- Phase 6: Partial Bunch Lifecycle (LogNetPartialBunch) ---

# Received New partial bunch (NetTraffic): "Received New partial bunch. It only contained NetGUIDs. Channel: 3 ChSequence: 954. NumBits Total: 0. NumBytes Left: 0. Rel: 1 CRC 0x0"
RECV_NEWPARTIAL_RE = re.compile(
    r'Received New partial bunch\. It only contained NetGUIDs\. Channel:\s*(\d+)\s+ChSequence:\s*(\d+)\.\s+NumBits Total:\s*(\d+)\.\s+NumBytes Left:\s*(\d+)\.\s+Rel:\s*(\d+)\s+CRC\s+(0x[0-9A-F]+)'
)

# Merging Partial Bunch: "Merging Partial Bunch: 1314 Bits."
PARTIAL_MERGE_RE = re.compile(r'Merging Partial Bunch:\s+(\d+)\s+Bits\.')

# Completed Partial Bunch: "Completed Partial Bunch. Channel: 3 ChSequence: 955. NumBits Total: 1314. NumBytes Left: 165. Rel: 1 CRC 0xEC55E9FC"
PARTIAL_COMPLETE_RE = re.compile(
    r'Completed Partial Bunch\. Channel:\s*(\d+)\s+ChSequence:\s*(\d+)\.\s+NumBits Total:\s*(\d+)\.\s+NumBytes Left:\s*(\d+)\.\s+Rel:\s*(\d+)\s+CRC\s+(0x[0-9A-F]+)'
)

# Incomplete partial bunch: "Incomplete partial bunch. Channel: 126 ChSequence: 15594"
PARTIAL_INCOMPLETE_RE = re.compile(r'Incomplete partial bunch\. Channel:\s*(\d+)\s+ChSequence:\s*(\d+)')

# --- Phase 7: Packet Flow ---

# UNetConnection::SendRawBunch: "UNetConnection::SendRawBunch. ChIndex: 0. Bits: 96. PacketId: 2361"
SEND_RAW_BUNCH_RE = re.compile(r'SendRawBunch\.\s+ChIndex:\s*(\d+)\.\s+Bits:\s*(\d+)\.\s+PacketId:\s*(\d+)')

# Received ack: "Received ack 2361"
RECV_ACK_RE = re.compile(r'Received ack\s+(\d+)')

# Received [N/M]: "Received [31/0]." (from LogNetFastTArray — array element receive)
# Handled by FADS_RECEIVED_RE above

# --- Phase 8: GUID References & Sub-Object Lifecycle ---

# FGuidReferences::UpdateUnmappedGUIDs: "FGuidReferences::UpdateUnmappedGUIDs: REMOVED unmapped property: Offset: 576, Guid: ObjectId: 3740 | ServerId: 60 | Randomizer: 1860730596, PropName: AppearanceComponent, ObjName: NPCAppearanceComponent"
GUID_REF_REMOVED_RE = re.compile(
    r'FGuidReferences::UpdateUnmappedGUIDs:\s+REMOVED\s+unmapped property:\s+Offset:\s*(\d+),\s+Guid:\s+ObjectId:\s*(\d+)\s*\|\s*ServerId:\s*(\d+)\s*\|\s*Randomizer:\s*(\d+),\s+PropName:\s*(\S+),\s+ObjName:\s*(\S+)'
)

# Sub-object add: "LevelSequenceActor_UAID_... (0x...) added replicated subobject AnimationPlayer (0x...) [COND_None]"
SUBOBJ_ADD_RE = re.compile(
    r'(\S+)\s+\((0x[0-9A-F]+)\)\s+added replicated subobject\s+(\S+)\s+\((0x[0-9A-F]+)\)(?:\s+\[(\S+)\])?'
)

# Sub-object remove: "LevelSequenceActor_0 (0x...) removed replicated subobject AnimationPlayer (0x...)"
SUBOBJ_REMOVE_RE = re.compile(
    r'(\S+)\s+\((0x[0-9A-F]+)\)\s+removed replicated subobject\s+(\S+)\s+\((0x[0-9A-F]+)\)'
)

# --- Phase 9: Unreliable Bunch ---

# Unreliable Bunch: "Unreliable Bunch, Channel 3: Size 3.4+105.1"
UNRELIABLE_BUNCH_RE = re.compile(r'Unreliable Bunch,\s+Channel\s+(\d+):\s+Size\s+([\d.]+)\+([\d.]+)')

# --- Phase 10: Actor Replication ---

# Actor: "Actor AoCPlayerControllerBP_C /Game/Levels/..."
ACTOR_RE = re.compile(r'Actor\s+(\S+)\s+(\S+)')

# --- Phase 11: Channel Open/Close ---

# ReceivedNextBunch: "ReceivedNextBunch: Channel now fully open. ChIndex: 3, OpenPacketId.First: 14289, OpenPacketId.Last: 14289"
CHANNEL_OPEN_RE = re.compile(
    r'ReceivedNextBunch:\s+Channel now fully open\.\s+ChIndex:\s*(\d+),\s+OpenPacketId\.First:\s*(\d+),\s+OpenPacketId\.Last:\s*(\d+)'
)

# ReceivedSequencedBunch: "UChannel::ReceivedSequencedBunch: Bunch.bClose == true. Calling ConditionalCleanUp. ChIndex: 127 Reason: Dormancy"
CHANNEL_CLOSE_RE = re.compile(
    r'UChannel::ReceivedSequencedBunch:\s+Bunch\.bClose\s*==\s*true\.\s+Calling ConditionalCleanUp\.\s+ChIndex:\s*(\d+)\s+Reason:\s*(\S+)'
)

# --- Phase 12: Raw Packet Flow ---

# Raw socket receive: "52.225: Received 37"
RAW_RECEIVE_RE = re.compile(r'(\d+\.\d+):\s+Received\s+(\d+)')

# Connection sending: "Connection IntrepidNetConnection_2147479179 (PendingTransfer: 0) Sending: Channel[0]. Seq 314. PacketId: 0"
CONNECTION_SEND_RE = re.compile(r'Connection\s+\S+\s+\(PendingTransfer:\s*\d+\)\s+Sending:\s+Channel\[(\d+)\]\.\s+Seq\s+(\d+)\.\s+PacketId:\s+(\d+)')

# Received outdated: "UNetConnection::ReceivedPacket: Received outdated bunch (Channel 0 Current Sequence 955)"
RECEIVED_OUTDATED_RE = re.compile(
    r'UNetConnection::ReceivedPacket:\s+Received outdated bunch\s+\(Channel\s+(\d+)\s+Current Sequence\s+(\d+)\)'
)

# --- Phase 13: PackageMap Serialization ---

# SerializeObject: "UPackageMapClient::SerializeObject Serialized Object NULL as <ObjectId: 10341530 | ServerId: 60 | Randomizer: 1860730596>"
SERIALIZE_OBJECT_RE = re.compile(
    r'Serialized Object\s+(NULL|(\S+))\s+as\s+<ObjectId:\s*(\d+)\s*\|\s*ServerId:\s*(\d+)\s*\|\s*Randomizer:\s*(\d+)>'
)

# SerializeNewActor START: "SerializeNewActor START"
SERIALIZE_NEW_ACTOR_START_RE = re.compile(r'SerializeNewActor\s+START')

# SerializeNewActor BitPos: "UPackageMapClient::SerializeNewActor BitPos: 0"
SERIALIZE_NEW_ACTOR_BITPOS_RE = re.compile(r'UPackageMapClient::SerializeNewActor\s+BitPos:\s*(\d+)')

# SerializeNewActor END: "SerializeNewActor END: Finished Serializing. Actor: Despawning_Interactable_Sparkly_ANV_FTUE_DiscardedWeapon17_C ..."
SERIALIZE_NEW_ACTOR_END_RE = re.compile(r'SerializeNewActor\s+END:\s+Finished Serializing\.\s+Actor:\s+(\S+)')

# Network checksum: "/Game/... has network checksum 1801619740"
NETWORK_CHECKSUM_RE = re.compile(r'(\S+)\s+has network checksum\s+(\d+)')

# --- Phase 14: Array Delta Events ---

# Array Changed: "Changed. ID: 1 -> Idx: 0"
ARRAY_CHANGED_RE = re.compile(r'Changed\.\s+ID:\s+(\d+)\s+->\s+Idx:\s+(\d+)')

# Array Deleting: "Deleting: 1"
ARRAY_DELETING_RE = re.compile(r'Deleting:\s+(\d+)')

# Array Implicit Delete: "Adding implicit delete for ElementID: 363. MostRecentArrayReplicationKey: 1804. Current Payload: [1809/1801]"
ARRAY_IMPLICIT_DELETE_RE = re.compile(
    r'Adding implicit delete for ElementID:\s+(\d+)\.\s+MostRecentArrayReplicationKey:\s+(\d+)\.\s+Current Payload:\s+\[([^\]]+)\]'
)

# --- Phase 15: Level Lifecycle ---

# BeginTearingDown: "BeginTearingDown for /Game/Levels/Character_Login/Character_Lobby"
LEVEL_TEARDOWN_RE = re.compile(r'BeginTearingDown for\s+(/\S+)')

# CleanupWorld: "UWorld::CleanupWorld for Character_Lobby, bSessionEnded=true, bCleanupResources=true"
LEVEL_CLEANUP_RE = re.compile(r'UWorld::CleanupWorld for\s+(\S+),\s+(.*)')

# Bringing World: "Bringing World /Game/Levels/Verra_World_Master/Verra_World_Master up for play"
LEVEL_LOAD_RE = re.compile(r'Bringing World\s+(/\S+)\s+up for play')


# ---------------------------------------------------------------------------
# Analyzers
# ---------------------------------------------------------------------------

class LogAnalyzer:
    def __init__(self, log_path: str):
        self.log_path = log_path
        self.channels: dict[int, ChannelLifecycle] = {}
        self.netguids: list[NetGUIDRegistration] = []
        self.subobjects: list[SubObjectInstantiation] = []
        # Phase 4: Array replication
        self.array_replication: list[ArrayReplicationEvent] = []
        self._fads_property: Optional[str] = None
        self._fads_direction: Optional[str] = None
        # Phase 5: Client RPC (consolidated)
        self.client_rpc: list[ClientRPC] = []
        # Phase 6: Partial bunch lifecycle
        self.partial_bunch_events: list[PartialBunchEvent] = []
        self._partial_bunch_channel: Optional[int] = None
        self._partial_bunch_seq: Optional[int] = None
        self._partial_bunch_bits: Optional[int] = None
        # Phase 7: Packet flow
        self.packet_flow: list[PacketFlowEvent] = []
        # Phase 8: GUID references & sub-object lifecycle
        self.guid_references: list[GUIDReferenceEvent] = []
        self.subobject_lifecycle: list[SubObjectLifecycleEvent] = []
        # Phase 9: Unreliable bunch
        self.unreliable_bunch: list[UnreliableBunchEvent] = []
        # Phase 10: Actor replication
        self.actor_replication: list[ActorReplicationEvent] = []
        # Phase 11: Channel open/close
        self.channel_open_close: list[ChannelOpenCloseEvent] = []
        # Phase 12: Raw packet flow
        self.raw_packet_receives: list[RawPacketReceive] = []
        self.client_sends: list[ClientSendEvent] = []
        self.packet_ordering_issues: list[PacketOrderingIssue] = []
        # Phase 13: PackageMap serialization
        self.serialize_object_events: list[SerializeObjectEvent] = []
        self.serialize_new_actor_events: list[SerializeNewActorEvent] = []
        self.network_checksums: list[NetworkChecksum] = []
        # Phase 14: Array delta events
        self.array_changed: list[ArrayChangedEvent] = []
        self.array_deleting: list[ArrayDeletingEvent] = []
        self.array_implicit_deletes: list[ArrayImplicitDeleteEvent] = []
        self._fads_property_current: Optional[str] = None
        # Phase 15: Level lifecycle
        self.level_lifecycle: list[LevelLifecycleEvent] = []
        # General
        self.current_anchor: Optional[Anchor] = None
        self.current_category: Optional[str] = None
        self.netguid_order = 0
        self.netguids_only_count = 0

    def _parse_anchor_line(self, message: str, frame: int = 0, ts: str = "") -> Optional[Anchor]:
        m = ANCHOR_RE.search(message)
        if not m:
            return None
        return Anchor.from_channel_line(
            ch=int(m.group(1)),
            seq=int(m.group(2)),
            packet_id=int(m.group(3)),
            frame=frame,
            ts=ts,
        )

    def _ensure_channel(self, ch_index: int) -> ChannelLifecycle:
        if ch_index not in self.channels:
            self.channels[ch_index] = ChannelLifecycle(index=ch_index)
        return self.channels[ch_index]

    def _set_anchor(self, anchor: Anchor):
        """Set the current anchor and propagate it to the last channel."""
        self.current_anchor = anchor
        if self.channels:
            last_ch = self.channels[max(self.channels.keys())]
            if not last_ch.first_anchor:
                last_ch.first_anchor = anchor.to_dict()
            last_ch.last_anchor = anchor.to_dict()

    def _current_anchor_dict(self) -> dict:
        if self.current_anchor:
            return self.current_anchor.to_dict()
        return {}

    # --- Phase 1: Channel Lifecycle ---

    def _handle_created_channel(self, message: str):
        m = CREATED_CHANNEL_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        ch_type = m.group(2)
        self._ensure_channel(ch).type = ch_type

    def _handle_bunch_create(self, message: str):
        m = BUNCH_CREATE_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        ch_name = m.group(2)
        ch_seq = int(m.group(3))
        flags_str = m.group(4)
        flags = {}
        for part in flags_str.split(','):
            part = part.strip()
            if ':' in part:
                k, v = part.split(':', 1)
                flags[k.strip()] = v.strip()
        self.channels[ch].events.append({
            'type': 'bunch_create',
            'ch_name': ch_name,
            'ch_seq': ch_seq,
            'flags': flags,
            'anchor': self._current_anchor_dict(),
        })

    def _handle_set_channel_actor(self, message: str):
        m = SET_CHANNEL_ACTOR_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        actor_class = m.group(2)
        actor_path = m.group(3)
        ch_obj = self._ensure_channel(ch)
        ch_obj.actor_class = actor_class
        ch_obj.actor_path = actor_path
        # Extract NetGUID from the rest of the line
        guid_m = re.search(r'NetGUID:\s+ObjectId:\s+(\d+)\s*\|\s*ServerId:\s*(\d+)\s*\|\s*Randomizer:\s*(\d+)', message)
        if guid_m:
            ch_obj.net_guid = f"ObjectId:{guid_m.group(1)}|ServerId:{guid_m.group(2)}|Randomizer:{guid_m.group(3)}"
        ch_obj.events.append({
            'type': 'set_channel_actor',
            'actor_class': actor_class,
            'actor_path': actor_path,
            'anchor': self._current_anchor_dict(),
        })

    def _handle_create_replicator(self, message: str):
        m = CREATE_REPLICATOR_RE.search(message)
        if not m:
            return
        actor_addr = m.group(1)
        actor_class = m.group(2)
        replicator_addr = m.group(3)
        # Find the last channel that has an actor set
        for ch in sorted(self.channels.keys(), reverse=True):
            ch_obj = self.channels[ch]
            if ch_obj.actor_class:
                ch_obj.replicator_addr = replicator_addr
                ch_obj.replicator_class = actor_class
                ch_obj.events.append({
                    'type': 'create_replicator',
                    'actor_addr': actor_addr,
                    'actor_class': actor_class,
                    'replicator_addr': replicator_addr,
                    'anchor': self._current_anchor_dict(),
                })
                break

    def _handle_bunch_size(self, message: str):
        m = RELIABLE_BUNCH_RE.search(message)
        if m:
            ch = int(m.group(1))
            seq = int(m.group(2))
            header = m.group(3)
            content = m.group(4)
            self._ensure_channel(ch).bunch_sizes.append({
                'seq': seq,
                'header': header,
                'content': content,
                'type': 'reliable',
                'anchor': self._current_anchor_dict(),
            })
            return

        m = BOPEN_BUNCH_RE.search(message)
        if m:
            ch = int(m.group(1))
            seq = int(m.group(2))
            header = m.group(3)
            content = m.group(4)
            self._ensure_channel(ch).bunch_sizes.append({
                'seq': seq,
                'header': header,
                'content': content,
                'type': 'bopen',
                'anchor': self._current_anchor_dict(),
            })

    def _handle_netguids_only(self, message: str):
        m = NETGUIDS_ONLY_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        seq = int(m.group(2))
        self._ensure_channel(ch).events.append({
            'type': 'netguids_only_bunch',
            'ch_seq': seq,
            'anchor': self._current_anchor_dict(),
        })

    def _handle_sent_rpc(self, message: str):
        m = SENT_RPC_RE.search(message)
        if not m:
            return
        actor_class = m.group(1)
        actor_path = m.group(2)
        rpc_name = m.group(3)
        payload_size = m.group(4)
        # Find the last channel with an actor
        for ch in sorted(self.channels.keys(), reverse=True):
            ch_obj = self.channels[ch]
            if ch_obj.actor_class:
                ch_obj.rpcs.append({
                    'actor_class': actor_class,
                    'rpc_name': rpc_name,
                    'payload_size': payload_size,
                    'anchor': self._current_anchor_dict(),
                })
                break

    def _handle_destroyed_channel(self, message: str):
        m = DESTROYED_CHANNEL_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        if ch in self.channels:
            self.channels[ch].destroyed = True
            self.channels[ch].destroy_reason = message.strip()
            self.channels[ch].events.append({
                'type': 'destroyed',
                'anchor': self._current_anchor_dict(),
            })

    # --- Phase 2: NetGUID Timeline ---

    def _handle_receive_guid_bunch(self, message: str):
        m = RECEIVE_GUID_BUNCH_RE.search(message)
        if not m:
            return
        count = int(m.group(1))
        packet_id = int(m.group(2))
        ch_seq = int(m.group(3))
        ch_index = int(m.group(4))
        anchor = Anchor(ch_index=ch_index, ch_seq=ch_seq, packet_id=packet_id)
        self.netguids_only_count = count
        self.netguids.append(NetGUIDRegistration(
            order=self.netguid_order,
            anchor=anchor.to_dict(),
            netguids_only=True,
            netguids_only_bunch_count=count,
            message=message.strip(),
        ))
        self.netguid_order += 1

    def _handle_load_object(self, message: str):
        m = LOAD_OBJECT_RE.search(message)
        if not m:
            return
        result = m.group(1)
        obj_id = int(m.group(2))
        server_id = int(m.group(3))
        randomizer = int(m.group(4))
        if self.netguids and self.netguids[-1].netguids_only:
            self.netguids[-1].object_id = obj_id
            self.netguids[-1].server_id = server_id
            self.netguids[-1].randomizer = randomizer
            self.netguids[-1].load_result = "NULL" if "NULL" in result else "invalid"
        else:
            self.netguids.append(NetGUIDRegistration(
                order=self.netguid_order,
                anchor=self._current_anchor_dict(),
                object_id=obj_id,
                server_id=server_id,
                randomizer=randomizer,
                load_result="NULL" if "NULL" in result else "invalid",
                message=message.strip(),
            ))
            self.netguid_order += 1

    def _handle_register_guid(self, message: str):
        m = REGISTER_GUID_RE.search(message)
        if not m:
            return
        obj_id = int(m.group(1))
        server_id = int(m.group(2))
        randomizer = int(m.group(3))
        path_name = m.group(4)
        outer_guid = f"ObjectId:{m.group(5)}|ServerId:{m.group(6)}|Randomizer:{m.group(7)}"
        self.netguids.append(NetGUIDRegistration(
            order=self.netguid_order,
            anchor=self._current_anchor_dict(),
            net_guid_value=f"ObjectId:{obj_id}|ServerId:{server_id}|Randomizer:{randomizer}",
            path_name=path_name,
            outer_guid=outer_guid,
            server_id=server_id,
            randomizer=randomizer,
            object_id=obj_id,
            message=message.strip(),
        ))
        self.netguid_order += 1

    # --- Phase 3: Sub-Object Instantiation ---

    def _handle_content_block(self, message: str):
        m = CONTENT_BLOCK_RE.search(message)
        if not m:
            return
        sub_class = m.group(1)
        actor_class = m.group(2)
        outer = m.group(3)
        anchor = self.current_anchor
        if not anchor:
            return
        self.subobjects.append(SubObjectInstantiation(
            actor_path=actor_class,
            actor_class=actor_class,
            sub_object_class=sub_class,
            outer=outer,
            anchor=anchor.to_dict(),
            channel_index=anchor.ch_index or 0,
            ch_seq=anchor.ch_seq or 0,
            packet_id=anchor.packet_id or 0,
        ))

    # --- Phase 4: Array Replication ---

    def _handle_fads_header(self, message: str):
        m = FADS_HEADER_RE.search(message)
        if not m:
            return
        prop_type = m.group(1)
        direction = m.group(3)
        self._fads_property = prop_type
        self._fads_direction = direction
        self._fads_property_current = prop_type  # Also track for Phase 14 handlers
        anchor = self._current_anchor_dict()
        self.array_replication.append(ArrayReplicationEvent(
            property_type=prop_type,
            direction=direction,
            event_type='header',
            anchor=anchor,
        ))

    def _handle_fads_numchanged(self, message: str):
        m = FADS_NUMCHANGED_RE.search(message)
        if not m:
            return
        num_changed = int(m.group(1))
        num_deletes = int(m.group(2))
        anchor = self._current_anchor_dict()
        self.array_replication.append(ArrayReplicationEvent(
            property_type=self._fads_property or '',
            direction=self._fads_direction or '',
            event_type='num_changed',
            num_changed=num_changed,
            num_deletes=num_deletes,
            anchor=anchor,
        ))

    def _handle_fads_newelement(self, message: str):
        m = FADS_NEWELEMENT_RE.search(message)
        if not m:
            return
        element_id = int(m.group(1))
        anchor = self._current_anchor_dict()
        self.array_replication.append(ArrayReplicationEvent(
            property_type=self._fads_property or '',
            direction=self._fads_direction or '',
            event_type='new_element',
            element_id=element_id,
            anchor=anchor,
        ))

    def _handle_fads_received(self, message: str):
        m = FADS_RECEIVED_RE.search(message)
        if not m:
            return
        element_count = int(m.group(1))
        anchor = self._current_anchor_dict()
        self.array_replication.append(ArrayReplicationEvent(
            property_type=self._fads_property or '',
            direction=self._fads_direction or '',
            event_type='received',
            element_count=element_count,
            anchor=anchor,
        ))

    # --- Phase 5: Client RPC (consolidated standalone) ---

    def _handle_client_rpc(self, message: str):
        m = SENT_RPC_RE.search(message)
        if not m:
            return
        actor_class = m.group(1)
        actor_path = m.group(2)
        rpc_name = m.group(3)
        payload_size = m.group(4)
        self.client_rpc.append(ClientRPC(
            actor_class=actor_class,
            actor_path=actor_path,
            rpc_name=rpc_name,
            payload_size=payload_size,
            anchor=self._current_anchor_dict(),
        ))

    # --- Phase 6: Partial Bunch Lifecycle ---

    def _handle_recv_newpartial(self, message: str):
        m = RECV_NEWPARTIAL_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        seq = int(m.group(2))
        bits = int(m.group(3))
        bytes_left = int(m.group(4))
        rel = int(m.group(5))
        crc = m.group(6)
        anchor = self._current_anchor_dict()
        self.partial_bunch_events.append(PartialBunchEvent(
            channel_index=ch,
            ch_seq=seq,
            event_type='receive',
            packet_id=anchor.get('packet_id'),
            bits=bits,
            num_bytes_left=bytes_left,
            reliable=rel,
            crc=crc,
            netguids_only=True,
            anchor=anchor,
        ))
        self._partial_bunch_channel = ch
        self._partial_bunch_seq = seq
        self._partial_bunch_bits = bits

    def _handle_partial_merge(self, message: str):
        m = PARTIAL_MERGE_RE.search(message)
        if not m:
            return
        bits = int(m.group(1))
        self._partial_bunch_bits = bits
        anchor = self._current_anchor_dict()
        self.partial_bunch_events.append(PartialBunchEvent(
            channel_index=self._partial_bunch_channel or 0,
            ch_seq=self._partial_bunch_seq or 0,
            event_type='merge',
            packet_id=anchor.get('packet_id'),
            bits=bits,
            anchor=anchor,
        ))

    def _handle_partial_complete(self, message: str):
        m = PARTIAL_COMPLETE_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        seq = int(m.group(2))
        bits = int(m.group(3))
        bytes_left = int(m.group(4))
        rel = int(m.group(5))
        crc = m.group(6)
        anchor = self._current_anchor_dict()
        self.partial_bunch_events.append(PartialBunchEvent(
            channel_index=ch,
            ch_seq=seq,
            event_type='complete',
            packet_id=anchor.get('packet_id'),
            bits=bits,
            num_bytes_left=bytes_left,
            reliable=rel,
            crc=crc,
            anchor=anchor,
        ))
        # Reset partial bunch tracking
        self._partial_bunch_channel = None
        self._partial_bunch_seq = None
        self._partial_bunch_bits = None

    def _handle_partial_incomplete(self, message: str):
        m = PARTIAL_INCOMPLETE_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        seq = int(m.group(2))
        anchor = self._current_anchor_dict()
        self.partial_bunch_events.append(PartialBunchEvent(
            channel_index=ch,
            ch_seq=seq,
            event_type='incomplete',
            packet_id=anchor.get('packet_id'),
            anchor=anchor,
        ))
        self._partial_bunch_channel = None
        self._partial_bunch_seq = None
        self._partial_bunch_bits = None

    # --- Phase 7: Packet Flow ---

    def _handle_send_raw(self, message: str):
        m = SEND_RAW_BUNCH_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        bits = int(m.group(2))
        packet_id = int(m.group(3))
        anchor = self._current_anchor_dict()
        self.packet_flow.append(PacketFlowEvent(
            event_type='send_raw',
            ch_index=ch,
            bits=bits,
            packet_id=packet_id,
            anchor=anchor,
        ))

    def _handle_recv_ack(self, message: str):
        m = RECV_ACK_RE.search(message)
        if not m:
            return
        packet_id = int(m.group(1))
        anchor = self._current_anchor_dict()
        self.packet_flow.append(PacketFlowEvent(
            event_type='recv_ack',
            packet_id=packet_id,
            anchor=anchor,
        ))

    def _handle_recv_raw(self, message: str):
        # "Received [31/0]." — array element receive or raw packet
        m = FADS_RECEIVED_RE.search(message)
        if not m:
            return
        element_count = int(m.group(1))
        anchor = self._current_anchor_dict()
        self.packet_flow.append(PacketFlowEvent(
            event_type='recv_raw',
            size_bytes=element_count,
            anchor=anchor,
        ))

    # --- Phase 8: GUID References ---

    def _handle_guid_reference(self, message: str):
        m = GUID_REF_REMOVED_RE.search(message)
        if not m:
            return
        offset = int(m.group(1))
        obj_id = int(m.group(2))
        server_id = int(m.group(3))
        randomizer = int(m.group(4))
        prop_name = m.group(5)
        obj_name = m.group(6)
        anchor = self._current_anchor_dict()
        self.guid_references.append(GUIDReferenceEvent(
            event_type='remove',
            object_id=obj_id,
            server_id=server_id,
            randomizer=randomizer,
            prop_name=prop_name,
            obj_name=obj_name,
            offset=offset,
            anchor=anchor,
        ))

    # --- Phase 8: Sub-Object Lifecycle ---

    def _handle_subobj_add(self, message: str):
        m = SUBOBJ_ADD_RE.search(message)
        if not m:
            return
        actor_name = m.group(1)
        actor_addr = m.group(2)
        sub_name = m.group(3)
        sub_addr = m.group(4)
        condition = m.group(5) if m.group(5) else None
        anchor = self._current_anchor_dict()
        self.subobject_lifecycle.append(SubObjectLifecycleEvent(
            event_type='add',
            actor_name=actor_name,
            actor_addr=actor_addr,
            sub_object_name=sub_name,
            sub_object_addr=sub_addr,
            condition=condition,
            anchor=anchor,
        ))

    def _handle_subobj_remove(self, message: str):
        m = SUBOBJ_REMOVE_RE.search(message)
        if not m:
            return
        actor_name = m.group(1)
        actor_addr = m.group(2)
        sub_name = m.group(3)
        sub_addr = m.group(4)
        anchor = self._current_anchor_dict()
        self.subobject_lifecycle.append(SubObjectLifecycleEvent(
            event_type='remove',
            actor_name=actor_name,
            actor_addr=actor_addr,
            sub_object_name=sub_name,
            sub_object_addr=sub_addr,
            anchor=anchor,
        ))

    # --- Phase 9: Unreliable Bunch ---

    def _handle_unreliable_bunch(self, message: str):
        m = UNRELIABLE_BUNCH_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        header = m.group(2)
        content = m.group(3)
        anchor = self._current_anchor_dict()
        self.unreliable_bunch.append(UnreliableBunchEvent(
            channel_index=ch,
            size_header=header,
            size_content=content,
            anchor=anchor,
        ))

    # --- Phase 10: Actor Replication ---

    def _handle_actor(self, message: str):
        m = ACTOR_RE.search(message)
        if not m:
            return
        actor_class = m.group(1)
        actor_path = m.group(2)
        # Only capture lines with /Game/ paths (actual actor replication, not SetChannelActor)
        if '/Game/' not in actor_path:
            return
        anchor = self._current_anchor_dict()
        self.actor_replication.append(ActorReplicationEvent(
            actor_class=actor_class,
            actor_path=actor_path,
            anchor=anchor,
        ))

    # --- Phase 11: Channel Open/Close ---

    def _handle_channel_open(self, message: str):
        m = CHANNEL_OPEN_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        open_first = int(m.group(2))
        open_last = int(m.group(3))
        anchor = self._current_anchor_dict()
        self.channel_open_close.append(ChannelOpenCloseEvent(
            event_type='open_complete',
            channel_index=ch,
            open_packet_first=open_first,
            open_packet_last=open_last,
            anchor=anchor,
        ))

    def _handle_channel_close(self, message: str):
        m = CHANNEL_CLOSE_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        reason = m.group(2)
        anchor = self._current_anchor_dict()
        self.channel_open_close.append(ChannelOpenCloseEvent(
            event_type='close',
            channel_index=ch,
            reason=reason,
            anchor=anchor,
        ))

    # --- Phase 12: Raw Packet Flow ---

    def _handle_raw_receive(self, message: str):
        m = RAW_RECEIVE_RE.search(message)
        if not m:
            return
        ts = m.group(1)
        size = int(m.group(2))
        anchor = self._current_anchor_dict()
        self.raw_packet_receives.append(RawPacketReceive(
            size_bytes=size,
            timestamp=ts,
            anchor=anchor,
        ))

    def _handle_connection_send(self, message: str):
        m = CONNECTION_SEND_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        seq = int(m.group(2))
        packet_id = int(m.group(3))
        anchor = self._current_anchor_dict()
        self.client_sends.append(ClientSendEvent(
            channel_index=ch,
            seq=seq,
            packet_id=packet_id,
            anchor=anchor,
        ))

    def _handle_received_outdated(self, message: str):
        m = RECEIVED_OUTDATED_RE.search(message)
        if not m:
            return
        ch = int(m.group(1))
        seq = int(m.group(2))
        anchor = self._current_anchor_dict()
        self.packet_ordering_issues.append(PacketOrderingIssue(
            channel_index=ch,
            current_sequence=seq,
            anchor=anchor,
        ))

    # --- Phase 13: PackageMap Serialization ---

    def _handle_serialize_object(self, message: str):
        m = SERIALIZE_OBJECT_RE.search(message)
        if not m:
            return
        # Group 1: "NULL" or path; Group 2: path (if not NULL); Groups 3-5: ObjectId, ServerId, Randomizer
        is_null = m.group(1) == 'NULL'
        if is_null:
            serialized_path = 'NULL'
            obj_id = int(m.group(3))
            srv_id = int(m.group(4))
            rnd = int(m.group(5))
        else:
            serialized_path = m.group(1)
            obj_id = int(m.group(3))
            srv_id = int(m.group(4))
            rnd = int(m.group(5))
        anchor = self._current_anchor_dict()
        self.serialize_object_events.append(SerializeObjectEvent(
            serialized_path=serialized_path,
            object_id=obj_id,
            server_id=srv_id,
            randomizer=rnd,
            anchor=anchor,
        ))

    def _handle_serialize_new_actor_start(self, message: str):
        m = SERIALIZE_NEW_ACTOR_START_RE.search(message)
        if not m:
            return
        anchor = self._current_anchor_dict()
        self.serialize_new_actor_events.append(SerializeNewActorEvent(
            event_type='start',
            anchor=anchor,
        ))

    def _handle_serialize_new_actor_bitpos(self, message: str):
        m = SERIALIZE_NEW_ACTOR_BITPOS_RE.search(message)
        if not m:
            return
        bit_pos = int(m.group(1))
        anchor = self._current_anchor_dict()
        self.serialize_new_actor_events.append(SerializeNewActorEvent(
            event_type='start',
            bit_pos=bit_pos,
            anchor=anchor,
        ))

    def _handle_serialize_new_actor_end(self, message: str):
        m = SERIALIZE_NEW_ACTOR_END_RE.search(message)
        if not m:
            return
        actor_name = m.group(1)
        anchor = self._current_anchor_dict()
        self.serialize_new_actor_events.append(SerializeNewActorEvent(
            event_type='end',
            actor_name=actor_name,
            anchor=anchor,
        ))

    def _handle_network_checksum(self, message: str):
        m = NETWORK_CHECKSUM_RE.search(message)
        if not m:
            return
        path = m.group(1)
        checksum = int(m.group(2))
        anchor = self._current_anchor_dict()
        self.network_checksums.append(NetworkChecksum(
            path=path,
            checksum=checksum,
            anchor=anchor,
        ))

    # --- Phase 14: Array Delta Events ---

    def _handle_array_changed(self, message: str):
        m = ARRAY_CHANGED_RE.search(message)
        if not m:
            return
        elem_id = int(m.group(1))
        idx = int(m.group(2))
        anchor = self._current_anchor_dict()
        self.array_changed.append(ArrayChangedEvent(
            element_id=elem_id,
            index=idx,
            property_type=self._fads_property_current,
            anchor=anchor,
        ))

    def _handle_array_deleting(self, message: str):
        m = ARRAY_DELETING_RE.search(message)
        if not m:
            return
        elem_id = int(m.group(1))
        anchor = self._current_anchor_dict()
        self.array_deleting.append(ArrayDeletingEvent(
            element_id=elem_id,
            property_type=self._fads_property_current,
            anchor=anchor,
        ))

    def _handle_array_implicit_delete(self, message: str):
        m = ARRAY_IMPLICIT_DELETE_RE.search(message)
        if not m:
            return
        elem_id = int(m.group(1))
        key = int(m.group(2))
        payload = m.group(3)
        anchor = self._current_anchor_dict()
        self.array_implicit_deletes.append(ArrayImplicitDeleteEvent(
            element_id=elem_id,
            most_recent_key=key,
            current_payload=payload,
            property_type=self._fads_property_current,
            anchor=anchor,
        ))

    # --- Main dispatch ---

    def process_line(self, frame: int, ts: str, category: str, message: str):
        # Update current anchor from any anchor line in the message
        anchor = self._parse_anchor_line(message, frame=frame, ts=ts)
        if anchor:
            self._set_anchor(anchor)
            # Also propagate to all channels
            for ch in self.channels.values():
                if not ch.first_anchor:
                    ch.first_anchor = anchor.to_dict()
                ch.last_anchor = anchor.to_dict()

        self.current_category = category

        if category == 'LogNetTraffic':
            self._handle_traffic_line(message)
        elif category == 'LogNetPackageMap':
            self._handle_packagemap_line(message)
        elif category == 'LogNetFastTArray':
            self._handle_fasttarray_line(message)
        elif category == 'LogNetPartialBunch':
            self._handle_partial_bunch_line(message)
        elif category == 'LogCore':
            self._handle_core_line(message)
        elif category == 'LogNetSubObject':
            self._handle_netsubobject_line(message)
        elif category == 'LogNetCore':
            self._handle_netcore_line(message)
        elif category == 'LogWorld':
            self._handle_world_line(message)

    def _handle_traffic_line(self, message: str):
        if CREATED_CHANNEL_RE.search(message):
            self._handle_created_channel(message)
        elif BUNCH_CREATE_RE.search(message):
            self._handle_bunch_create(message)
        elif SET_CHANNEL_ACTOR_RE.search(message):
            self._handle_set_channel_actor(message)
        elif CREATE_REPLICATOR_RE.search(message):
            self._handle_create_replicator(message)
        elif RELIABLE_BUNCH_RE.search(message) or BOPEN_BUNCH_RE.search(message):
            self._handle_bunch_size(message)
        elif NETGUIDS_ONLY_RE.search(message):
            self._handle_netguids_only(message)
        elif SENT_RPC_RE.search(message):
            self._handle_sent_rpc(message)
            self._handle_client_rpc(message)  # Also track in standalone RPC list
        elif DESTROYED_CHANNEL_RE.search(message):
            self._handle_destroyed_channel(message)
        elif CONTENT_BLOCK_RE.search(message):
            self._handle_content_block(message)
        elif RECV_NEWPARTIAL_RE.search(message):
            self._handle_recv_newpartial(message)
        elif PARTIAL_MERGE_RE.search(message):
            self._handle_partial_merge(message)
        elif PARTIAL_COMPLETE_RE.search(message):
            self._handle_partial_complete(message)
        elif PARTIAL_INCOMPLETE_RE.search(message):
            self._handle_partial_incomplete(message)
        elif SEND_RAW_BUNCH_RE.search(message):
            self._handle_send_raw(message)
        elif RECV_ACK_RE.search(message):
            self._handle_recv_ack(message)
        elif UNRELIABLE_BUNCH_RE.search(message):
            self._handle_unreliable_bunch(message)
        elif ACTOR_RE.search(message):
            self._handle_actor(message)
        elif CHANNEL_OPEN_RE.search(message):
            self._handle_channel_open(message)
        elif CHANNEL_CLOSE_RE.search(message):
            self._handle_channel_close(message)
        elif RAW_RECEIVE_RE.search(message):
            self._handle_raw_receive(message)
        elif CONNECTION_SEND_RE.search(message):
            self._handle_connection_send(message)
        elif RECEIVED_OUTDATED_RE.search(message):
            self._handle_received_outdated(message)

    def _handle_partial_bunch_line(self, message: str):
        if RECV_NEWPARTIAL_RE.search(message):
            self._handle_recv_newpartial(message)
        elif PARTIAL_MERGE_RE.search(message):
            self._handle_partial_merge(message)
        elif PARTIAL_COMPLETE_RE.search(message):
            self._handle_partial_complete(message)
        elif PARTIAL_INCOMPLETE_RE.search(message):
            self._handle_partial_incomplete(message)

    def _handle_packagemap_line(self, message: str):
        if RECEIVE_GUID_BUNCH_RE.search(message):
            self._handle_receive_guid_bunch(message)
        elif LOAD_OBJECT_RE.search(message):
            self._handle_load_object(message)
        elif REGISTER_GUID_RE.search(message):
            self._handle_register_guid(message)
        elif SERIALIZE_OBJECT_RE.search(message):
            self._handle_serialize_object(message)
        elif SERIALIZE_NEW_ACTOR_START_RE.search(message):
            self._handle_serialize_new_actor_start(message)
        elif SERIALIZE_NEW_ACTOR_BITPOS_RE.search(message):
            self._handle_serialize_new_actor_bitpos(message)
        elif SERIALIZE_NEW_ACTOR_END_RE.search(message):
            self._handle_serialize_new_actor_end(message)
        elif NETWORK_CHECKSUM_RE.search(message):
            self._handle_network_checksum(message)

    def _handle_fasttarray_line(self, message: str):
        if FADS_HEADER_RE.search(message):
            self._handle_fads_header(message)
        elif FADS_NUMCHANGED_RE.search(message):
            self._handle_fads_numchanged(message)
        elif FADS_NEWELEMENT_RE.search(message):
            self._handle_fads_newelement(message)
        elif FADS_RECEIVED_RE.search(message):
            self._handle_fads_received(message)
            self._handle_recv_raw(message)  # Also track in packet flow
        elif ARRAY_CHANGED_RE.search(message):
            self._handle_array_changed(message)
        elif ARRAY_DELETING_RE.search(message):
            self._handle_array_deleting(message)
        elif ARRAY_IMPLICIT_DELETE_RE.search(message):
            self._handle_array_implicit_delete(message)

    def _handle_core_line(self, message: str):
        if GUID_REF_REMOVED_RE.search(message):
            self._handle_guid_reference(message)

    def _handle_world_line(self, message: str):
        if LEVEL_TEARDOWN_RE.search(message):
            self._handle_level_teardown(message)
        elif LEVEL_CLEANUP_RE.search(message):
            self._handle_level_cleanup(message)
        elif LEVEL_LOAD_RE.search(message):
            self._handle_level_load(message)

    def _handle_level_teardown(self, message: str):
        m = LEVEL_TEARDOWN_RE.search(message)
        if not m:
            return
        level_name = m.group(1)
        anchor = self._current_anchor_dict()
        self.level_lifecycle.append(LevelLifecycleEvent(
            event_type='teardown',
            level_name=level_name,
            details=message.strip(),
            anchor=anchor,
        ))

    def _handle_level_cleanup(self, message: str):
        m = LEVEL_CLEANUP_RE.search(message)
        if not m:
            return
        level_name = m.group(1)
        details = m.group(2)
        anchor = self._current_anchor_dict()
        self.level_lifecycle.append(LevelLifecycleEvent(
            event_type='cleanup',
            level_name=level_name,
            details=details.strip(),
            anchor=anchor,
        ))

    def _handle_level_load(self, message: str):
        m = LEVEL_LOAD_RE.search(message)
        if not m:
            return
        level_name = m.group(1)
        anchor = self._current_anchor_dict()
        self.level_lifecycle.append(LevelLifecycleEvent(
            event_type='load',
            level_name=level_name,
            details=message.strip(),
            anchor=anchor,
        ))

    def _handle_netsubobject_line(self, message: str):
        if SUBOBJ_ADD_RE.search(message):
            self._handle_subobj_add(message)
        elif SUBOBJ_REMOVE_RE.search(message):
            self._handle_subobj_remove(message)

    def _handle_netcore_line(self, message: str):
        if GUID_REF_REMOVED_RE.search(message):
            self._handle_guid_reference(message)


# ---------------------------------------------------------------------------
# File I/O
# ---------------------------------------------------------------------------

def write_json(path: str, data):
    with open(path, 'w', encoding='utf-8') as f:
        json.dump(data, f, indent=2, ensure_ascii=False, default=lambda o: o.to_dict() if hasattr(o, 'to_dict') else str(o))
    print(f"  Wrote {path} ({os.path.getsize(path):,} bytes)")


def process_log(log_path: str, output_dir: str):
    print(f"Processing: {log_path}")
    analyzer = LogAnalyzer(log_path)

    total_lines = 0
    net_traffic = 0
    net_packagemap = 0
    net_fasttarray = 0
    net_subobject = 0
    net_core = 0
    core = 0
    netcore = 0
    world = 0

    with open(log_path, 'r', encoding='utf-8-sig', errors='replace') as f:
        for line in f:
            total_lines += 1
            try:
                j = json.loads(line)
            except (json.JSONDecodeError, ValueError):
                continue
            frame = j.get('frame', 0)
            ts = j.get('timestamp', '')
            category = j.get('category', '')
            message = j.get('message', '')
            if not message:
                continue

            if category == 'LogNetTraffic':
                net_traffic += 1
            elif category == 'LogNetPackageMap':
                net_packagemap += 1
            elif category == 'LogNetFastTArray':
                net_fasttarray += 1
            elif category == 'LogNetSubObject':
                net_subobject += 1
            elif category == 'LogCore':
                core += 1
            elif category == 'LogNetCore':
                netcore += 1
            elif category == 'LogWorld':
                world += 1

            analyzer.process_line(frame, ts, category, message)

    print(f"  Total lines: {total_lines:,}")
    print(f"  LogNetTraffic: {net_traffic:,}")
    print(f"  LogNetPackageMap: {net_packagemap:,}")
    print()

    # --- Output Phase 1: Channel Lifecycle ---
    ch_path = os.path.join(output_dir, 'channel_lifecycle.json')
    ch_data = {}
    for ch_id in sorted(analyzer.channels.keys()):
        ch = analyzer.channels[ch_id]
        ch_data[str(ch_id)] = ch.to_dict()
    write_json(ch_path, ch_data)

    # Summary
    total_ch = len(analyzer.channels)
    with_actors = sum(1 for c in analyzer.channels.values() if c.actor_class)
    with_rpc = sum(1 for c in analyzer.channels.values() if c.rpcs)
    destroyed = sum(1 for c in analyzer.channels.values() if c.destroyed)
    print(f"  Channels: {total_ch} total, {with_actors} with actors, {with_rpc} with RPCs, {destroyed} destroyed")

    # --- Output Phase 2: NetGUID Timeline ---
    ng_path = os.path.join(output_dir, 'netguid_timeline.json')
    ng_data = [ng.to_dict() for ng in analyzer.netguids]
    write_json(ng_path, ng_data)

    netguids_only = sum(1 for ng in analyzer.netguids if ng.netguids_only)
    netguids_path = sum(1 for ng in analyzer.netguids if ng.path_name)
    netguids_load_null = sum(1 for ng in analyzer.netguids if ng.load_result == 'NULL')
    print(f"  NetGUID registrations: {len(analyzer.netguids)} total")
    print(f"    NetGUIDs-only bunches: {netguids_only}")
    print(f"    Path registrations: {netguids_path}")
    print(f"    Load NULL: {netguids_load_null}")

    # --- Output Phase 3: Sub-Object Instantiation ---
    so_path = os.path.join(output_dir, 'subobject_instantiation.json')
    so_data = [so.to_dict() for so in analyzer.subobjects]
    write_json(so_path, so_data)

    # Group by actor
    by_actor = {}
    for so in analyzer.subobjects:
        by_actor.setdefault(so.actor_class, []).append(so.sub_object_class)
    print(f"  Sub-object instantiations: {len(analyzer.subobjects)}")
    print(f"    Unique actor classes with sub-objects: {len(by_actor)}")
    for actor, subs in sorted(by_actor.items(), key=lambda x: -len(x[1]))[:10]:
        print(f"    {actor}: {len(subs)} sub-objects ({', '.join(set(subs))})")

    # --- Output Phase 4: Array Replication ---
    ar_path = os.path.join(output_dir, 'array_replication.json')
    ar_data = [a.to_dict() for a in analyzer.array_replication]
    write_json(ar_path, ar_data)
    fads_reading = sum(1 for a in analyzer.array_replication if a.event_type == 'header' and a.direction == 'Reading')
    fads_writing = sum(1 for a in analyzer.array_replication if a.event_type == 'header' and a.direction == 'Writing')
    fads_gather = sum(1 for a in analyzer.array_replication if a.event_type == 'header' and a.direction == 'GatherGuidReferences')
    fads_numchanged = sum(1 for a in analyzer.array_replication if a.event_type == 'num_changed')
    fads_newelem = sum(1 for a in analyzer.array_replication if a.event_type == 'new_element')
    fads_received = sum(1 for a in analyzer.array_replication if a.event_type == 'received')
    print(f"  Array replication events: {len(analyzer.array_replication)}")
    print(f"    Headers: {fads_reading} reading, {fads_writing} writing, {fads_gather} gather")
    print(f"    NumChanged: {fads_numchanged}, NewElements: {fads_newelem}, Received: {fads_received}")

    # --- Output Phase 5: Client RPC (consolidated) ---
    cr_path = os.path.join(output_dir, 'client_rpc.json')
    cr_data = [r.to_dict() for r in analyzer.client_rpc]
    write_json(cr_path, cr_data)
    rpc_types = {}
    for r in analyzer.client_rpc:
        rpc_types[r.rpc_name] = rpc_types.get(r.rpc_name, 0) + 1
    print(f"  Client RPCs: {len(analyzer.client_rpc)} total, {len(rpc_types)} unique types")
    for name, count in sorted(rpc_types.items(), key=lambda x: -x[1])[:10]:
        print(f"    {name}: {count}")

    # --- Output Phase 6: Partial Bunch Lifecycle ---
    pb_path = os.path.join(output_dir, 'partial_bunch_lifecycle.json')
    pb_data = [p.to_dict() for p in analyzer.partial_bunch_events]
    write_json(pb_path, pb_data)
    pb_receives = sum(1 for p in analyzer.partial_bunch_events if p.event_type == 'receive')
    pb_merges = sum(1 for p in analyzer.partial_bunch_events if p.event_type == 'merge')
    pb_completes = sum(1 for p in analyzer.partial_bunch_events if p.event_type == 'complete')
    pb_incomplete = sum(1 for p in analyzer.partial_bunch_events if p.event_type == 'incomplete')
    print(f"  Partial bunch events: {len(analyzer.partial_bunch_events)}")
    print(f"    Receives: {pb_receives}, Merges: {pb_merges}, Completes: {pb_completes}, Incomplete: {pb_incomplete}")

    # --- Output Phase 7: Packet Flow ---
    pf_path = os.path.join(output_dir, 'packet_flow.json')
    pf_data = [p.to_dict() for p in analyzer.packet_flow]
    write_json(pf_path, pf_data)
    pf_send = sum(1 for p in analyzer.packet_flow if p.event_type == 'send_raw')
    pf_recv_ack = sum(1 for p in analyzer.packet_flow if p.event_type == 'recv_ack')
    pf_recv_raw = sum(1 for p in analyzer.packet_flow if p.event_type == 'recv_raw')
    print(f"  Packet flow events: {len(analyzer.packet_flow)}")
    print(f"    Sends: {pf_send}, ACKs: {pf_recv_ack}, Raw receives: {pf_recv_raw}")

    # --- Output Phase 8: GUID References ---
    gr_path = os.path.join(output_dir, 'guid_references.json')
    gr_data = [g.to_dict() for g in analyzer.guid_references]
    write_json(gr_path, gr_data)
    print(f"  GUID reference events: {len(analyzer.guid_references)}")

    # --- Output Phase 8: Sub-Object Lifecycle ---
    sl_path = os.path.join(output_dir, 'subobject_lifecycle.json')
    sl_data = [s.to_dict() for s in analyzer.subobject_lifecycle]
    write_json(sl_path, sl_data)
    sl_add = sum(1 for s in analyzer.subobject_lifecycle if s.event_type == 'add')
    sl_remove = sum(1 for s in analyzer.subobject_lifecycle if s.event_type == 'remove')
    print(f"  Sub-object lifecycle events: {len(analyzer.subobject_lifecycle)}")
    print(f"    Adds: {sl_add}, Removes: {sl_remove}")

    # --- Output Phase 9: Unreliable Bunch ---
    ub_path = os.path.join(output_dir, 'unreliable_bunch.json')
    ub_data = [u.to_dict() for u in analyzer.unreliable_bunch]
    write_json(ub_path, ub_data)
    ub_by_channel = {}
    for u in analyzer.unreliable_bunch:
        ub_by_channel.setdefault(u.channel_index, 0)
        ub_by_channel[u.channel_index] += 1
    print(f"  Unreliable bunch events: {len(analyzer.unreliable_bunch)}")
    print(f"    Channels with unreliable: {len(ub_by_channel)}")
    for ch, cnt in sorted(ub_by_channel.items(), key=lambda x: -x[1])[:10]:
        print(f"    Channel {ch}: {cnt}")

    # --- Output Phase 10: Actor Replication ---
    ar_path = os.path.join(output_dir, 'actor_replication.json')
    ar_data = [a.to_dict() for a in analyzer.actor_replication]
    write_json(ar_path, ar_data)
    ar_by_class = {}
    for a in analyzer.actor_replication:
        ar_by_class.setdefault(a.actor_class, 0)
        ar_by_class[a.actor_class] += 1
    print(f"  Actor replication events: {len(analyzer.actor_replication)}")
    print(f"    Unique actor classes: {len(ar_by_class)}")
    for cls, cnt in sorted(ar_by_class.items(), key=lambda x: -x[1])[:15]:
        print(f"    {cls}: {cnt}")

    # --- Output Phase 11: Channel Open/Close ---
    coc_path = os.path.join(output_dir, 'channel_open_close.json')
    coc_data = [c.to_dict() for c in analyzer.channel_open_close]
    write_json(coc_path, coc_data)
    coc_open = sum(1 for c in analyzer.channel_open_close if c.event_type == 'open_complete')
    coc_close = sum(1 for c in analyzer.channel_open_close if c.event_type == 'close')
    print(f"  Channel open/close events: {len(analyzer.channel_open_close)}")
    print(f"    Opens: {coc_open}, Closes: {coc_close}")

    # --- Output Phase 12: Raw Packet Flow ---
    rpr_path = os.path.join(output_dir, 'raw_packet_flow.json')
    rpr_data = {
        'raw_receives': [r.to_dict() for r in analyzer.raw_packet_receives],
        'client_sends': [s.to_dict() for s in analyzer.client_sends],
        'ordering_issues': [o.to_dict() for o in analyzer.packet_ordering_issues],
    }
    write_json(rpr_path, rpr_data)
    print(f"  Raw packet flow:")
    print(f"    Raw receives: {len(analyzer.raw_packet_receives)}")
    print(f"    Client sends: {len(analyzer.client_sends)}")
    print(f"    Ordering issues: {len(analyzer.packet_ordering_issues)}")

    # --- Output Phase 13: PackageMap Serialization ---
    pms_path = os.path.join(output_dir, 'packagemap_serialization.json')
    pms_data = {
        'serialize_object': [s.to_dict() for s in analyzer.serialize_object_events],
        'serialize_new_actor': [s.to_dict() for s in analyzer.serialize_new_actor_events],
        'network_checksums': [c.to_dict() for c in analyzer.network_checksums],
    }
    write_json(pms_path, pms_data)
    so_null = sum(1 for s in analyzer.serialize_object_events if s.serialized_path == 'NULL')
    so_path_count = sum(1 for s in analyzer.serialize_object_events if s.serialized_path != 'NULL')
    sna_start = sum(1 for s in analyzer.serialize_new_actor_events if s.event_type == 'start')
    sna_end = sum(1 for s in analyzer.serialize_new_actor_events if s.event_type == 'end')
    print(f"  PackageMap serialization:")
    print(f"    SerializeObject: {len(analyzer.serialize_object_events)} ({so_path_count} paths, {so_null} NULL)")
    print(f"    SerializeNewActor: {sna_start} start, {sna_end} end")
    print(f"    Network checksums: {len(analyzer.network_checksums)}")

    # --- Output Phase 14: Array Delta Events ---
    ade_path = os.path.join(output_dir, 'array_delta_events.json')
    ade_data = {
        'changed': [c.to_dict() for c in analyzer.array_changed],
        'deleting': [d.to_dict() for d in analyzer.array_deleting],
        'implicit_deletes': [i.to_dict() for i in analyzer.array_implicit_deletes],
    }
    write_json(ade_path, ade_data)
    print(f"  Array delta events:")
    print(f"    Changed: {len(analyzer.array_changed)}")
    print(f"    Deleting: {len(analyzer.array_deleting)}")
    print(f"    Implicit deletes: {len(analyzer.array_implicit_deletes)}")

    # --- Output Phase 15: Level Lifecycle ---
    ll_path = os.path.join(output_dir, 'level_lifecycle.json')
    ll_data = [l.to_dict() for l in analyzer.level_lifecycle]
    write_json(ll_path, ll_data)
    ll_teardown = sum(1 for l in analyzer.level_lifecycle if l.event_type == 'teardown')
    ll_cleanup = sum(1 for l in analyzer.level_lifecycle if l.event_type == 'cleanup')
    ll_load = sum(1 for l in analyzer.level_lifecycle if l.event_type == 'load')
    print(f"  Level lifecycle events: {len(analyzer.level_lifecycle)}")
    print(f"    Teardowns: {ll_teardown}, Cleanups: {ll_cleanup}, Loads: {ll_load}")

    print()
    print("Done.")


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------

if __name__ == '__main__':
    if len(sys.argv) < 2:
        print(f"Usage: {sys.argv[0]} <path-to-AOC.log> [output-dir]")
        sys.exit(1)

    log_path = sys.argv[1]
    output_dir = sys.argv[2] if len(sys.argv) > 2 else os.path.dirname(log_path)

    os.makedirs(output_dir, exist_ok=True)
    process_log(log_path, output_dir)
