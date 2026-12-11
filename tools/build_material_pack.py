"""Package the original ambientCG PBR maps; no executable files or image rewriting.

Download Plaster001_2K-JPG.zip and Tiles107_2K-JPG.zip from ambientcg.com/get?file=...
into .tools/material-sources before running this script.
"""
from pathlib import Path
import hashlib
import json
import zipfile

ROOT = Path(__file__).resolve().parents[1]
DEST = ROOT / 'native/Materials/Starter'
DEST.mkdir(parents=True, exist_ok=True)
materials = []
for source, ident, name, size, depth, roughness in [
    ('Plaster001', 'white-plaster', '白色粉刷牆面', 1.0, 0.25, 1.0),
    ('Tiles107', 'white-porcelain', '白色瓷磚・無縫連續面', 0.6, 0.12, 0.65),
]:
    maps = {}
    hashes = {}
    with zipfile.ZipFile(ROOT / f'.tools/material-sources/{source}_2K-JPG.zip') as archive:
        for key, suffix in [('Color', 'Color'), ('Normal', 'NormalGL'), ('Roughness', 'Roughness')]:
            filename = f'{source}_{suffix}.jpg'
            data = archive.read(f'{source}_2K-JPG_{suffix}.jpg')
            (DEST / filename).write_bytes(data)
            maps[key] = filename
            hashes[filename] = hashlib.sha256(data).hexdigest()
    materials.append(dict(Id=ident, Name=name, **maps, Sha256=hashes,
        DefaultSize=size, NormalDepth=depth, RoughnessScale=roughness,
        MirrorRepeat=source == 'Tiles107',
        SampleRegion=[16/2048, 16/2048, 224/2048, 224/2048] if source == 'Tiles107' else [0, 0, 1, 1],
        Source=f'https://ambientcg.com/view?id={source}', License='CC0-1.0'))
manifest = dict(Format='homeform-material-pack-v1', Id='homeform-surfaces', Version='1.0.0',
                Name='白牆與無縫瓷面', Materials=materials)
(DEST / 'catalog.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')
license_text = '''ambientCG materials — CC0 1.0 Universal
https://docs.ambientcg.com/license/
https://creativecommons.org/publicdomain/zero/1.0/
Plaster001: https://ambientcg.com/view?id=Plaster001
Tiles107: https://ambientcg.com/view?id=Tiles107
Original 2K JPG color, OpenGL normal and roughness maps are redistributed unchanged.
Porcelain uses mirrored sampling inside a single tile (pixels 16..240) to exclude grout
and bevels from every map. This is a continuous porcelain surface approximation,
not an installation drawing or a simulation of real tile joints.
'''
(DEST / 'LICENSE.txt').write_text(license_text, encoding='utf-8')
output = ROOT / 'material-packs/starter/Homeform-Surfaces-1.0.0.zip'
output.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(output, 'w', zipfile.ZIP_DEFLATED) as archive:
    for path in sorted(DEST.iterdir()):
        if path.suffix in ('.jpg', '.json', '.txt'):
            entry = zipfile.ZipInfo(path.name, date_time=(2026, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            entry.external_attr = 0o100644 << 16
            archive.writestr(entry, path.read_bytes())
digest = hashlib.sha256(output.read_bytes()).hexdigest()
output.with_suffix('.zip.sha256').write_text(f'{digest}  {output.name}\n', encoding='ascii')
print(f'{output} ({output.stat().st_size:,} bytes) SHA256 {digest}')
