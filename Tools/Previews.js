// Encode the actual Windows review captures. Run after Review.ps1 -Display.
// npm install --prefix Logs/PreviewTools --ignore-scripts gifenc@1.0.3 pngjs@7.0.0
const path = require('path'), fs = require('fs');
const root = path.resolve(__dirname, '..');
const library = name => require(path.join(root, 'Logs', 'PreviewTools', 'node_modules', name));
const {GIFEncoder, quantize, applyPalette} = library('gifenc');
const {PNG} = library('pngjs');
const source = process.argv[2] || path.join(root, 'Logs');
function read(name, wide) {
  const shot = PNG.sync.read(fs.readFileSync(path.join(source, 'Review' + name + '.png')));
  if (shot.width !== 1280 || shot.height !== 720) throw Error('Expected a 1280x720 review');
  // README cards preserve the full display, including the 4:3 stage's side bars.
  if (wide) return {rgba:shot.data,width:shot.width,height:shot.height};
  const width = 640, height = 480;
  const step = wide ? 2 : 1.5, origin = wide ? 0 : 160;
  const rgba = new Uint8Array(width * height * 4);
  for (let y=0; y<height; y++) for (let x=0; x<width; x++) {
    const i = (Math.floor(y*step)*shot.width + origin + Math.floor(x*step))*4;
    for (let k=0;k<4;k++) rgba[4*(y*width+x)+k]=shot.data[i+k];
  }
  return {rgba,width,height};
}
function encode(file, frames, wide=false) {
  if(process.argv.length>3 && !process.argv.slice(3).includes(file)) return;
  const encoder=GIFEncoder();
  for (const [name,delay] of frames) {
    const {rgba,width,height}=read(name,wide);
    const palette=quantize(rgba,256);
    encoder.writeFrame(applyPalette(rgba,palette),width,height,{palette,delay,repeat:0});
  }
  encoder.finish();
  const bytes = encoder.bytes();
  fs.writeFileSync(path.join(root,'Docs',file+'.gif'), bytes);
  console.log(file,frames.length,bytes.length);
}
encode('Carousel', Array.from({length:20},(_,i)=>[i?'Carousel'+i:'LegacyClasses',i%10?50:1850]));
encode('Legacy', [['Legacy',2700],['LegacyTitle',1650],['EarlyRoster',1400],['RosterAttack',480],['EarlyRoster',650],
  ...Array.from({length:20},(_,i)=>[i?'Carousel'+i:'LegacyClasses',i%10?60:1450]),['EarlyDeath',1750]],true);
encode('Workshop', [['Studio0',2500],['Studio1',2250],['Studio2',2000],
  ...Array.from({length:5},(_,i)=>['StudioPlay'+i,i===4?1100:140]),['Studio3',1800]],true);
encode('Spellfire',Array.from({length:36},(_,i)=>['Coast'+i,i%2?60:50]),true);
encode('Loot', [['Loot',1700],['LootTaken',1250]],true);
