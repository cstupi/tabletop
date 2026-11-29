import { readFileSync } from 'node:fs';
import { Document, WebIO } from '@gltf-transform/core';
import { KHRMeshQuantization } from '@gltf-transform/extensions';
import { describe, expect, it } from 'vitest';
import { exportGlb, readGlb } from '../src/lib/mesh/glb';
import { creasedNormals } from '../src/lib/mesh/normals';
import { parseStl } from '../src/lib/mesh/stl';
import { bounds } from '../src/lib/mesh/types';
import { weld } from '../src/lib/mesh/weld';

describe('glb', () => {
  it('writes a GLB that reads back with the same triangles and extent', async () => {
    const b = readFileSync('tests/fixtures/cylinder-binary.stl');
    const mesh = creasedNormals(weld(parseStl(b.buffer.slice(b.byteOffset, b.byteOffset + b.byteLength))));
    const glb = await exportGlb(mesh, 'cylinder');
    expect(new TextDecoder().decode(glb.subarray(0, 4))).toBe('glTF');
    expect(new DataView(glb.buffer, glb.byteOffset).getUint32(4, true)).toBe(2);
    const json = JSON.parse(new TextDecoder().decode(glb.subarray(20, 20 + new DataView(glb.buffer, glb.byteOffset).getUint32(12, true))));
    expect(json.meshes[0].primitives[0].attributes).toHaveProperty('NORMAL');
    expect(json.images).toBeUndefined();
    expect(json.scene).toBe(0);   // the default scene: without it Godot warns and picks the first
    const back = await readGlb(glb);
    expect(back.triangles).toBe(256);
    expect(bounds(back.positions)).toEqual(bounds(mesh.positions));
  });

  it('reads a KHR_mesh_quantization GLB: normalized int16 positions under the node\'s translation and scale', async () => {
    const doc = new Document();
    doc.createExtension(KHRMeshQuantization).setRequired(true);
    const buffer = doc.createBuffer();
    // A box from (-1, 2, -3) to (3, 4, 5): centre (1, 3, 1), half extent 4, so the quantized corners are ±32767 on x and z.
    const q = (v: number) => Math.round(v * 32767);
    const position = doc.createAccessor().setType('VEC3').setNormalized(true).setBuffer(buffer)
      .setArray(new Int16Array([q(-0.5), q(-0.25), q(-1), q(0.5), q(0.25), q(1), q(0.5), q(-0.25), q(-1)]));
    const normal = doc.createAccessor().setType('VEC3').setNormalized(true).setBuffer(buffer).setArray(new Int8Array([0, 127, 0, 0, 127, 0, 0, 127, 0]));
    const prim = doc.createPrimitive().setAttribute('POSITION', position).setAttribute('NORMAL', normal);
    const node = doc.createNode('q').setMesh(doc.createMesh('q').addPrimitive(prim)).setTranslation([1, 3, 1]).setScale([4, 4, 4]);
    doc.getRoot().setDefaultScene(doc.createScene('q').addChild(node));
    const glb = await new WebIO().registerExtensions([KHRMeshQuantization]).writeBinary(doc);
    expect(JSON.parse(new TextDecoder().decode(glb.subarray(20, 20 + new DataView(glb.buffer, glb.byteOffset).getUint32(12, true)))).extensionsRequired)
      .toEqual(['KHR_mesh_quantization']);
    const back = await readGlb(glb);
    expect(back.triangles).toBe(1);
    const b = bounds(back.positions);
    for (const [got, want] of [[b.min, [-1, 2, -3]], [b.max, [3, 4, 5]]] as const)
      for (let i = 0; i < 3; i++) expect(got[i]).toBeCloseTo(want[i]!, 3);
  });
});
