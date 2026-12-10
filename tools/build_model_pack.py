"""Build small, editable furniture definitions into portable glTF 2.0 GLB files.

Only Python's standard library is required. Every part is a named primitive so a
future editor can change materials or replace an individual component.
"""

from __future__ import annotations

import argparse
import json
import math
import struct
import zipfile
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
PACK = ROOT / "model-packs" / "starter"


def cube_geometry():
    faces = [
        ((0, 0, 1), [(-.5, -.5, .5), (.5, -.5, .5), (.5, .5, .5), (-.5, .5, .5)]),
        ((0, 0, -1), [(.5, -.5, -.5), (-.5, -.5, -.5), (-.5, .5, -.5), (.5, .5, -.5)]),
        ((1, 0, 0), [(.5, -.5, .5), (.5, -.5, -.5), (.5, .5, -.5), (.5, .5, .5)]),
        ((-1, 0, 0), [(-.5, -.5, -.5), (-.5, -.5, .5), (-.5, .5, .5), (-.5, .5, -.5)]),
        ((0, 1, 0), [(-.5, .5, .5), (.5, .5, .5), (.5, .5, -.5), (-.5, .5, -.5)]),
        ((0, -1, 0), [(-.5, -.5, -.5), (.5, -.5, -.5), (.5, -.5, .5), (-.5, -.5, .5)]),
    ]
    positions, normals, indices = [], [], []
    for normal, corners in faces:
        first = len(positions)
        positions.extend(corners)
        normals.extend([normal] * 4)
        indices.extend(first + offset for offset in (0, 1, 2, 0, 2, 3))
    return positions, normals, indices


def cylinder_geometry(segments=24):
    positions, normals, indices = [], [], []
    for direction in (1, -1):
        center = len(positions)
        positions.append((0, direction * .5, 0))
        normals.append((0, direction, 0))
        for step in range(segments):
            angle = step * 2 * math.pi / segments
            positions.append((math.cos(angle) * .5, direction * .5, math.sin(angle) * .5))
            normals.append((0, direction, 0))
        for step in range(segments):
            a, b = center + 1 + step, center + 1 + (step + 1) % segments
            indices.extend((center, b, a) if direction > 0 else (center, a, b))
    for step in range(segments):
        a, b = step * 2 * math.pi / segments, (step + 1) * 2 * math.pi / segments
        first = len(positions)
        for angle, y in ((a, -.5), (b, -.5), (b, .5), (a, .5)):
            x, z = math.cos(angle), math.sin(angle)
            positions.append((x * .5, y, z * .5))
            normals.append((x, 0, z))
        indices.extend(first + offset for offset in (0, 2, 1, 0, 3, 2))
    return positions, normals, indices


def color_factor(hex_color):
    if len(hex_color) != 7 or not hex_color.startswith("#"):
        raise ValueError(f"Expected #RRGGBB colour, got {hex_color!r}")
    return [int(hex_color[index:index + 2], 16) / 255 for index in (1, 3, 5)] + [1]


def build_glb(definition):
    gltf = {
        "asset": {"version": "2.0", "generator": "Homeform model pack builder"},
        "scene": 0,
        "scenes": [{"nodes": [0]}],
        "nodes": [{"name": definition["name"], "children": []}],
        "meshes": [], "materials": [], "buffers": [], "bufferViews": [], "accessors": [],
        "extras": {"source": definition["reference_url"], "accuracy": "visual approximation"},
    }
    binary = bytearray()

    def accessor(values, component_type, kind, target):
        while len(binary) % 4:
            binary.append(0)
        offset = len(binary)
        if component_type == 5126:
            flattened = [float(component) for value in values for component in value]
            binary.extend(struct.pack("<" + "f" * len(flattened), *flattened))
        else:
            binary.extend(struct.pack("<" + "H" * len(values), *values))
        view = len(gltf["bufferViews"])
        gltf["bufferViews"].append({"buffer": 0, "byteOffset": offset,
                                     "byteLength": len(binary) - offset, "target": target})
        index = len(gltf["accessors"])
        entry = {"bufferView": view, "componentType": component_type,
                 "count": len(values), "type": kind}
        if kind == "VEC3":
            entry["min"] = [min(value[axis] for value in values) for axis in range(3)]
            entry["max"] = [max(value[axis] for value in values) for axis in range(3)]
        gltf["accessors"].append(entry)
        return index

    shapes = {}
    for name, geometry in (("box", cube_geometry()), ("cylinder", cylinder_geometry())):
        positions, normals, indices = geometry
        shapes[name] = {
            "POSITION": accessor(positions, 5126, "VEC3", 34962),
            "NORMAL": accessor(normals, 5126, "VEC3", 34962),
            "indices": accessor(indices, 5123, "SCALAR", 34963),
        }

    material_ids = {}
    for name, color in definition["materials"].items():
        material_ids[name] = len(gltf["materials"])
        gltf["materials"].append({"name": name, "pbrMetallicRoughness": {
            "baseColorFactor": color_factor(color), "metallicFactor": 0,
            "roughnessFactor": .82}})

    mesh_ids = {}
    for part in definition["parts"]:
        shape, material = part["shape"], part["material"]
        if shape not in shapes or material not in material_ids:
            raise ValueError(f"Unknown shape or material in {part['name']}")
        position, size = part["center_m"], part["size_m"]
        if len(position) != 3 or len(size) != 3 or any(v <= 0 for v in size):
            raise ValueError(f"Invalid position or size in {part['name']}")
        key = (shape, material)
        if key not in mesh_ids:
            mesh_ids[key] = len(gltf["meshes"])
            geometry = shapes[shape]
            gltf["meshes"].append({"name": f"{shape}_{material}", "primitives": [{
                "attributes": {"POSITION": geometry["POSITION"], "NORMAL": geometry["NORMAL"]},
                "indices": geometry["indices"], "material": material_ids[material]}]})
        node = len(gltf["nodes"])
        gltf["nodes"].append({"name": part["name"], "mesh": mesh_ids[key],
                              "translation": position, "scale": size})
        gltf["nodes"][0]["children"].append(node)

    dimensions = definition["dimensions_m"]
    if len(dimensions) != 3 or any(value <= 0 for value in dimensions):
        raise ValueError("dimensions_m must be positive width, height, depth")
    tolerance = .001
    for part in definition["parts"]:
        for axis, limit in enumerate(dimensions):
            low = part["center_m"][axis] - part["size_m"][axis] / 2
            high = part["center_m"][axis] + part["size_m"][axis] / 2
            allowed_low = -limit / 2 if axis != 1 else 0
            allowed_high = limit / 2 if axis != 1 else limit
            if low < allowed_low - tolerance or high > allowed_high + tolerance:
                raise ValueError(f"{part['name']} exceeds declared dimensions")

    gltf["buffers"] = [{"byteLength": len(binary)}]
    encoded = json.dumps(gltf, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode()
    encoded += b" " * (-len(encoded) % 4)
    binary.extend(b"\0" * (-len(binary) % 4))
    length = 12 + 8 + len(encoded) + 8 + len(binary)
    return (struct.pack("<4sII", b"glTF", 2, length)
            + struct.pack("<I4s", len(encoded), b"JSON") + encoded
            + struct.pack("<I4s", len(binary), b"BIN\0") + binary)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="verify committed pack files are current")
    args = parser.parse_args()
    entries = []
    for source in sorted((PACK / "source").glob("*.json")):
        definition = json.loads(source.read_text(encoding="utf-8"))
        filename = definition["id"] + ".glb"
        destination = PACK / "models" / filename
        data = build_glb(definition)
        if args.check:
            if not destination.exists() or destination.read_bytes() != data:
                raise SystemExit(f"Outdated model: {destination}")
        else:
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(data)
        entries.append({key: definition[key] for key in
                        ("id", "name", "reference_url", "reference_product_code", "dimensions_m")}
                       | {"file": "models/" + filename, "accuracy": "visual approximation"})
        print(f"{'Checked' if args.check else 'Built'} {destination.relative_to(ROOT)} ({len(data)} bytes)")
    import hashlib
    for entry in entries:
        entry["sha256"] = hashlib.sha256((PACK / entry["file"]).read_bytes()).hexdigest()
    manifest = json.dumps({"format": "homeform-model-pack-v1", "id": "homeform-starter", "version": "1.0.0", "name": "基本家具套件",
                           "models": entries}, ensure_ascii=False, indent=2) + "\n"
    catalog = PACK / "catalog.json"
    if args.check:
        if not catalog.exists() or catalog.read_text(encoding="utf-8") != manifest:
            raise SystemExit(f"Outdated catalog: {catalog}")
    else:
        catalog.write_bytes(manifest.encode("utf-8"))

    archive = PACK / "Homeform-Starter-Model-Pack.zip"
    from io import BytesIO
    output = BytesIO()
    with zipfile.ZipFile(output, "w", compression=zipfile.ZIP_DEFLATED) as package:
        files = [PACK / "README.md", catalog]
        files.extend(sorted((PACK / "models").glob("*.glb")))
        files.extend(sorted((PACK / "source").glob("*.json")))
        for path in files:
            info = zipfile.ZipInfo("Homeform-Starter-Model-Pack/" + path.relative_to(PACK).as_posix(),
                                   date_time=(2020, 1, 1, 0, 0, 0))
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            info.compress_type = zipfile.ZIP_DEFLATED
            # Canonical line endings keep checksums identical on Windows/macOS/Linux.
            content = path.read_text(encoding="utf-8").encode("utf-8") if path.suffix in {".json", ".md"} else path.read_bytes()
            package.writestr(info, content)
    if args.check:
        if not archive.exists() or archive.read_bytes() != output.getvalue():
            raise SystemExit(f"Outdated archive: {archive}")
    else:
        archive.write_bytes(output.getvalue())
    print(f"{'Checked' if args.check else 'Built'} {archive.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
