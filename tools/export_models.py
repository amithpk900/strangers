"""Takes the house and the small things out of the browser game as Assets/Resources/Models/house.glb,
with the furniture from Blender already standing in the rooms. Run it again after changing the furniture.
Needs the browser game on port 5180 (npm run dev in ../strangers-3d) and Python Playwright."""
import base64
import json
from pathlib import Path
from playwright.sync_api import sync_playwright

OUT = Path(__file__).resolve().parent.parent / 'Assets' / 'Resources'
JS = '''async () => {
  const load = (p) => import(p), S = await (await fetch('/src/things.js')).text(), M = await (await fetch('/src/house.js')).text();
  const url = (text, end) => text.match(new RegExp(`from ["']([^"']*${end}[^"']*)["']`))[1];
  const THREE = await load(url(M, 'three.js')), B = await load(url(M, 'BufferGeometryUtils'));
  const house = await load('/src/house.js'), models = await load('/src/models.js'), things = await load('/src/things.js');
  const { GLTFLoader } = await load(url(await (await fetch('/src/game.js')).text(), 'GLTFLoader'));
  models.useFurniture((await new GLTFLoader().loadAsync('/furniture.glb')).scene);
  const names = [...S.matchAll(/^  (\\w+): \\(g\\)/gm)].map((x) => x[1]), out = [], solids = {};
  const push = (name, g) => { const w = B.mergeVertices(g, 1e-5), a = w.attributes, b = (x) => { const u = new Uint8Array(x.buffer, x.byteOffset, x.byteLength); let s = ''; for (let i = 0; i < u.length; i += 32768) s += String.fromCharCode(...u.subarray(i, i + 32768)); return btoa(s); };
    out.push({ name, n: a.position.count, i: b(new Uint32Array(w.index.array)), position: b(a.position.array), normal: b(a.normal.array), ink: b(a.ink.array), uv: a.uv ? b(a.uv.array) : null }); };
  for (const era of ['early', 'late', 'front']) { const h = house.buildHouse({ era }); push('house_' + era, h.geometry); solids[era] = h.solids; h.pictures.forEach((p, i) => push(`picture_${era}_${i}_${p.name}`, p.geometry)); }
  const thing = things.makeThings(new THREE.MeshBasicMaterial());
  for (const n of names) push(n, thing(n).geometry);
  return { out, solids };
}'''


def glb(meshes):
    data, views, accs, gm, nodes = bytearray(), [], [], [], []

    def acc(b64, n, comp, kind, target):
        raw = base64.b64decode(b64)
        views.append({'buffer': 0, 'byteOffset': len(data), 'byteLength': len(raw), 'target': target})
        data.extend(raw)
        accs.append({'bufferView': len(views) - 1, 'componentType': comp, 'count': n, 'type': kind})
        return len(accs) - 1
    for m in meshes:
        at = {'POSITION': acc(m['position'], m['n'], 5126, 'VEC3', 34962), 'NORMAL': acc(m['normal'], m['n'], 5126, 'VEC3', 34962), '_INK': acc(m['ink'], m['n'], 5126, 'SCALAR', 34962)}
        if m['uv']:
            at['TEXCOORD_0'] = acc(m['uv'], m['n'], 5126, 'VEC2', 34962)
        gm.append({'name': m['name'], 'primitives': [{'attributes': at, 'indices': acc(m['i'], len(base64.b64decode(m['i'])) // 4, 5125, 'SCALAR', 34963)}]})
        nodes.append({'name': m['name'], 'mesh': len(gm) - 1})
    j = json.dumps({'asset': {'version': '2.0'}, 'scene': 0, 'scenes': [{'nodes': list(range(len(nodes)))}], 'nodes': nodes, 'meshes': gm, 'accessors': accs, 'bufferViews': views, 'buffers': [{'byteLength': len(data)}]}).encode()
    j += b' ' * (-len(j) % 4)
    return b'glTF' + (2).to_bytes(4, 'little') + (28 + len(j) + len(data)).to_bytes(4, 'little') + len(j).to_bytes(4, 'little') + b'JSON' + j + len(data).to_bytes(4, 'little') + b'BIN\0' + data


with sync_playwright() as p:
    b = p.chromium.launch(channel='chrome')
    page = b.new_page()
    page.goto('http://127.0.0.1:5180/people.html')
    r = page.evaluate(JS)
    b.close()
for d in ('Models', 'Data'):
    (OUT / d).mkdir(parents=True, exist_ok=True)
(OUT / 'Models' / 'house.glb').write_bytes(glb(r['out']))
(OUT / 'Data' / 'solids.json').write_text(json.dumps({k: [{a: round(v, 4) for a, v in s.items()} for s in x] for k, x in r['solids'].items()}))
print(len(r['out']), 'models,', {m['name']: m['n'] for m in r['out'] if m['name'].startswith('house')}, [m['name'] for m in r['out'] if not m['name'].startswith(('house', 'picture'))])
