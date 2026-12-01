from pathlib import Path
import math
import re
import struct


def u16(*values):
    return struct.pack(">" + "H" * len(values), *values)


def s16(*values):
    return struct.pack(">" + "h" * len(values), *values)


def u32(*values):
    return struct.pack(">" + "I" * len(values), *values)


def pad(data):
    return data + bytes((-len(data)) % 4)


def checksum(data):
    data = pad(data)
    return sum(struct.unpack(">" + "I" * (len(data) // 4), data)) & 0xffffffff


def glyph(pattern):
    points = []
    ends = []
    for row, cells in enumerate(pattern.split("/")):
        for col, cell in enumerate(cells):
            if cell == "1":
                x, y = col * 100, (6 - row) * 100
                points.extend([(x, y), (x, y + 100), (x + 100, y + 100), (x + 100, y)])
                ends.append(len(points) - 1)
    header = s16(len(ends), 0, 0, 500 if points else 0, 700 if points else 0)
    if not points:
        return header + u16(0)
    dx, dy = [], []
    previous_x, previous_y = 0, 0
    for x, y in points:
        dx.append(x - previous_x)
        dy.append(y - previous_y)
        previous_x, previous_y = x, y
    return header + u16(*ends) + u16(0) + bytes([1] * len(points)) + s16(*dx) + s16(*dy)


def build():
    root = Path(__file__).resolve().parents[1]
    source = (root / "Assets/Mokra/Editor/MokraRetroAssets.cs").read_text(encoding="utf-8")
    patterns = dict(re.findall(r'"(.):([01/]+)"', source))
    patterns[":"] = "00000/00110/00110/00000/00110/00110/00000"
    patterns[" "] = "00000/00000/00000/00000/00000/00000/00000"
    patterns["\\"] = "10000/10000/01000/00100/00010/00001/00001"
    glyphs = [glyph(patterns["?"])]
    glyphs.extend(glyph(patterns.get(chr(code).upper(), patterns["?"])) for code in range(32, 127))
    offsets, glyf = [0], b""
    for entry in glyphs:
        glyf += pad(entry)
        offsets.append(len(glyf))
    count = len(glyphs)
    tables = {}
    tables["glyf"] = glyf
    tables["loca"] = u32(*offsets)
    tables["head"] = u32(0x10000, 0x10000, 0, 0x5f0f3cf5) + u16(3, 800) + bytes(16) + s16(0, 0, 500, 700) + u16(0, 8) + s16(2, 1, 0)
    tables["hhea"] = u32(0x10000) + s16(700, -100, 100) + u16(600) + s16(0, 100, 500, 1, 0, 0, 0, 0, 0, 0, 0) + u16(count)
    tables["hmtx"] = (u16(600) + s16(0)) * count
    tables["maxp"] = u32(0x10000) + u16(count, 140, 35, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0)
    mapping = u16(4, 32, 0, 4, 4, 1, 0, 126, 0xffff, 0, 32, 0xffff) + s16(-31, 1) + u16(0, 0)
    tables["cmap"] = u16(0, 1, 3, 1) + u32(12) + mapping
    names = {0: "Original Mokra pixel glyph artwork.", 1: "Mokra Terminal", 2: "Regular", 3: "MokraTerminal-1.0", 4: "Mokra Terminal Regular", 5: "Version 1.0", 6: "MokraTerminal-Regular"}
    records, strings = b"", b""
    for key, value in sorted(names.items()):
        encoded = value.encode("utf-16-be")
        records += u16(3, 1, 0x409, key, len(encoded), len(strings))
        strings += encoded
    tables["name"] = u16(0, len(names), 6 + 12 * len(names)) + records + strings
    tables["post"] = u32(0x30000, 0) + s16(-75, 50) + u32(1, 0, 0, 0, 0)
    tables["OS/2"] = u16(0) + s16(600) + u16(400, 5, 0) + s16(650, 600, 0, 75, 650, 600, 0, 350, 50, 350, 0) + bytes([2, 11, 6, 9, 3, 8, 4, 2, 2, 4]) + u32(1, 0, 0, 0) + b"MOKR" + u16(0x40, 32, 126) + s16(700, -100, 100) + u16(800, 200)
    number = len(tables)
    power = 2 ** int(math.log2(number))
    header = u32(0x10000) + u16(number, power * 16, int(math.log2(number)), number * 16 - power * 16)
    directory, payload, offset = b"", b"", 12 + 16 * number
    locations = {}
    for tag, data in sorted(tables.items()):
        locations[tag] = offset
        directory += tag.encode("ascii") + u32(checksum(data), offset, len(data))
        payload += pad(data)
        offset += len(pad(data))
    result = bytearray(header + directory + payload)
    adjustment = (0xb1b0afba - checksum(result)) & 0xffffffff
    struct.pack_into(">I", result, locations["head"] + 8, adjustment)
    assert checksum(result) == 0xb1b0afba
    output = root / "Assets/Mokra/Resources/MokraTerminalTypeface.ttf"
    output.write_bytes(result)
    print("Original Mokra TrueType font generated:", len(result), "bytes")


if __name__ == "__main__":
    build()
