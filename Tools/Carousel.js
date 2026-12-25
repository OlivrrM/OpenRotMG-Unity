// Package the Unity review frames as a lossless APNG. No external modules.
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const root = path.resolve(__dirname, '..');
const chunks = [];
const crc = Array.from({length: 256}, (_, n) => {
  for (let i = 0; i < 8; i++) n = (n >>> 1) ^ ((n & 1) ? 0xedb88320 : 0);
  return n;
});
function words(...values) {
  const b = Buffer.alloc(values.length * 4);
  values.forEach((v, i) => b.writeUInt32BE(v, 4 * i));
  return b;
}
function chunk(type, ...data) {
  const body = Buffer.concat([Buffer.from(type), ...data]);
  let c = -1;
  for (const v of body) c = (c >>> 8) ^ crc[(c ^ v) & 255];
  chunks.push(words(body.length - 4), body, words((~c) >>> 0));
}
let seq = 0, header;
for (let i = 0; i < 20; i++) {
  const name = i ? 'Carousel' + i : 'LegacyClasses';
  const frame = fs.readFileSync(path.join(root, 'Logs', 'Review' + name + '.png'));
  const parts = [];
  for (let p = 8; p < frame.length;) {
    const length = frame.readUInt32BE(p);
    const type = frame.toString('ascii', p + 4, p + 8);
    const payload = frame.subarray(p + 8, p + 8 + length);
    if (type === 'IHDR') {
      if (i === 0) {
        header = payload;
        chunks.push(frame.subarray(0, 8));
        chunk('IHDR', header);
        chunk('acTL', words(20, 0));
      }
      if (!payload.equals(header) || header[9] !== 2) throw Error('Expected consistent RGB captures');
    }
    if (type === 'IDAT') parts.push(payload);
    p += 12 + length;
  }
  // The actual turn takes 500 ms. Hold both class descriptions for reading.
  const duration = i % 10 === 0 ? 2000 : 50;
  const control = Buffer.alloc(6);
  control.writeUInt16BE(duration, 0);
  control.writeUInt16BE(1000, 2);
  chunk('fcTL', words(seq++), header.subarray(0, 8), words(0, 0), control);
  const raw = zlib.inflateSync(Buffer.concat(parts));
  const encoded = zlib.deflateSync(raw, {level: 9});
  if (i) chunk('fdAT', words(seq++), encoded);
  else chunk('IDAT', encoded);
}
chunk('IEND');
fs.writeFileSync(path.join(root, 'Docs', 'Carousel.png'), Buffer.concat(chunks));
