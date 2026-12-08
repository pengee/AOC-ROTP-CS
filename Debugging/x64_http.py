#!/usr/bin/env python3
"""r111o HW-READ session driver: call x64dbg-MCP tools over its HTTP endpoint.

Usage: python -I x64_http.py <tool_name> '<json-args>'
Prints the JSON result of tools/call on stdout.
"""
import json
import sys
import urllib.request

URL = "http://10.10.10.10:3000/mcp"


def call(tool, args=None):
    req = urllib.request.Request(
        URL,
        data=json.dumps({
            "jsonrpc": "2.0", "id": 1, "method": "tools/call",
            "params": {"name": tool, "arguments": args or {}},
        }).encode(),
        headers={"Content-Type": "application/json"},
    )
    with urllib.request.urlopen(req, timeout=60) as r:
        d = json.load(r)
    if "error" in d:
        return d["error"]
    res = d["result"]
    # MCP wraps payloads in content[0].text (JSON string) — unwrap when possible
    if isinstance(res, dict) and "content" in res:
        for c in res["content"]:
            if c.get("type") == "text":
                try:
                    return json.loads(c["text"])
                except Exception:
                    return c["text"]
    return res


if __name__ == "__main__":
    tool = sys.argv[1]
    args = json.loads(sys.argv[2]) if len(sys.argv) > 2 else {}
    print(json.dumps(call(tool, args), ensure_ascii=False))
