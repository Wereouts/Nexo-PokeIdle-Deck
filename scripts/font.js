// Builds the UI fonts from Jersey 10/15 (SIL OFL 1.1): one extra pixel between letters, renamed.
// Usage: node scripts/font.js <source.ttf> <output.ttf> <family> <pixels-per-em>
const fs = require('fs');
const [, , source, output, family, grid] = process.argv;
const b = fs.readFileSync(source), count = b.readUInt16BE(4), tables = [];
for (let i = 0; i < count; i++) {
  const o = 12 + i * 16, start = b.readUInt32BE(o + 8);
  tables.push({ tag: b.toString('latin1', o, o + 4), data: Buffer.from(b.subarray(start, start + b.readUInt32BE(o + 12))) });
}
const table = t => tables.find(x => x.tag === t);
const pixel = Math.round(table('head').data.readUInt16BE(18) / Number(grid));
const hhea = table('hhea').data, hmtx = table('hmtx').data;
for (let i = 0; i < hhea.readUInt16BE(34); i++) {
  const advance = hmtx.readUInt16BE(i * 4);
  if (advance) hmtx.writeUInt16BE(advance + pixel, i * 4);
}
hhea.writeUInt16BE(hhea.readUInt16BE(10) + pixel, 10);
const old = table('name').data, strings = old.readUInt16BE(4), names = {};
for (let i = 0; i < old.readUInt16BE(2); i++) {
  const o = 6 + i * 12; if (old.readUInt16BE(o) !== 3) continue;
  const at = strings + old.readUInt16BE(o + 10);
  names[old.readUInt16BE(o + 6)] = Buffer.from(old.subarray(at, at + old.readUInt16BE(o + 8))).swap16().toString('utf16le');
}
const ps = family.replace(/ /g, '');
const kept = { 0: names[0], 1: family, 2: 'Regular', 3: ps + '-Regular', 4: family, 5: names[5], 6: ps + '-Regular', 13: names[13], 14: names[14] };
const records = Object.entries(kept).filter(x => x[1]).map(([id, v]) => [Number(id), Buffer.from(v, 'utf16le').swap16()]);
const head = Buffer.alloc(6 + records.length * 12); head.writeUInt16BE(records.length, 2); head.writeUInt16BE(head.length, 4);
let offset = 0;
records.forEach(([id, v], i) => { [3, 1, 0x409, id, v.length, offset].forEach((n, k) => head.writeUInt16BE(n, 6 + i * 12 + k * 2)); offset += v.length; });
table('name').data = Buffer.concat([head, ...records.map(r => r[1])]);
const sum = d => { let s = 0; for (let i = 0; i < d.length; i += 4) s = (s + d.readUInt32BE(i)) >>> 0; return s; };
const pad = d => Buffer.concat([d, Buffer.alloc((4 - d.length % 4) % 4)]);
const kept2 = tables.filter(t => !['DSIG', 'hdmx', 'LTSH', 'VDMX'].includes(t.tag));
table('head').data.writeUInt32BE(0, 8);
const n = kept2.length, dir = Buffer.alloc(12 + n * 16), p2 = 2 ** Math.floor(Math.log2(n));
b.copy(dir, 0, 0, 4); [n, p2 * 16, Math.log2(p2), (n - p2) * 16].forEach((v, i) => dir.writeUInt16BE(v, 4 + i * 2));
let at = dir.length;
kept2.forEach((t, i) => { const d = pad(t.data), o = 12 + i * 16; dir.write(t.tag, o, 'latin1'); dir.writeUInt32BE(sum(d), o + 4); dir.writeUInt32BE(at, o + 8); dir.writeUInt32BE(t.data.length, o + 12); t.at = at; at += d.length; });
const out = Buffer.concat([dir, ...kept2.map(t => pad(t.data))]);
out.writeUInt32BE((0xB1B0AFBA - sum(out)) >>> 0, table('head').at + 8);
fs.writeFileSync(output, out);
