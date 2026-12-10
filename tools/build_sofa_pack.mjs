// Dependency-free, deterministic upholstered mesh + embedded PBR texture builder.
// Run: node tools/build_sofa_pack.mjs [--check]
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {deflateSync, deflateRawSync} from 'node:zlib';
import {createHash} from 'node:crypto';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const pack = path.join(root, 'model-packs/lounge');
const def = JSON.parse(fs.readFileSync(path.join(pack, 'source/sofa-230.json'), 'utf8'));
const check = process.argv.includes('--check');
const modelOnly = process.argv.includes('--model-only');
function save(relative, bytes) {
  const dest = path.join(pack, relative);
  if (check) {
    if (!fs.existsSync(dest) || !fs.readFileSync(dest).equals(Buffer.from(bytes))) throw Error(`Outdated: ${relative}`);
  } else { fs.mkdirSync(path.dirname(dest), {recursive:true}); fs.writeFileSync(dest, bytes); }
}
const crcTable = Array.from({length:256}, (_,i) => {
  for(let j=0;j<8;j++) i=(i&1)?0xedb88320^(i>>>1):i>>>1;
  return i>>>0;
});
function crc32(b) {let c=0xffffffff; for(const v of b)c=crcTable[(c^v)&255]^(c>>>8);return (c^0xffffffff)>>>0;}
function png(w,h,rgb) {
  function chunk(type,data) {
    const t=Buffer.from(type), header=Buffer.alloc(4), tail=Buffer.alloc(4);
    header.writeUInt32BE(data.length); tail.writeUInt32BE(crc32(Buffer.concat([t,data])));
    return Buffer.concat([header,t,data,tail]);
  }
  const header=Buffer.alloc(13);header.writeUInt32BE(w);header.writeUInt32BE(h,4);header[8]=8;header[9]=2;
  const scan=Buffer.alloc(h*(w*3+1));for(let y=0;y<h;y++)rgb.copy(scan,y*(w*3+1)+1,y*w*3,(y+1)*w*3);
  return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',header),chunk('IDAT',deflateSync(scan,{level:9})),chunk('IEND',Buffer.alloc(0))]);
}
function textures() {
  const n=512, color=Buffer.alloc(n*n*3), normal=Buffer.alloc(n*n*3);
  let seed=2309977;const noise=()=>{seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;return (seed>>>0)/4294967296;};
  for(let y=0;y<n;y++)for(let x=0;x<n;x++) {
    const k=(y*n+x)*3;
    const thread = 1.5*Math.sin(x*Math.PI/2)+1.7*Math.sin(y*Math.PI/2)+0.8*Math.sin((x+y)*Math.PI/4);
    const fleck=(noise()-.5)*12 + thread;
    for(let c=0;c<3;c++)color[k+c]=Math.round(def.fabric.color_srgb[c]+fleck);
    normal[k]=Math.round(128+6*Math.cos(x*Math.PI/2));
    normal[k+1]=Math.round(128+6*Math.cos(y*Math.PI/2));normal[k+2]=255;
  }
  return [png(n,n,color),png(n,n,normal)];
}
const sub=(a,b)=>a.map((v,i)=>v-b[i]);
const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=a=>{const l=Math.hypot(...a);return a.map(v=>v/(l||1));};
const signedPow=(v,p)=>Math.sign(v)*Math.abs(v)**p;
const meshes=[];
// Superellipsoid pillows sampled on six cube faces: smooth normals without pole singularities.
function point(part,q) {
  const p=part.power, f=Math.pow(q.reduce((s,v)=>s+Math.abs(v)**p,0),-1/p);
  let a=q.map(v=>v*f);
  let v=a.map((v,i)=>v*part.size[i]/2);
  if(part.arm) {
    // Full, convex outer sides; the top and base gather gently toward the inside.
    v[0]*=1-.12*a[1]*a[1];
    v[2]+=.014*a[1];
  }
  if(part.back) v[2]-=.045*a[1];
  if(part.seat) {
    v[1]-=.009*Math.max(0,a[1])*(1-a[0]*a[0])*(1-a[2]*a[2]);
  }
  return v.map((v,i)=>v+part.center[i]);
}
function pillow(part) {
  const pos=[],norm=[],uv=[],ind=[],steps=part.material===2?4:22;
  for(let axis=0;axis<3;axis++)for(const sign of [-1,1]) {
    const u=(axis+1)%3,v=(axis+2)%3,first=pos.length;
    const at=(s,t)=>{const q=[0,0,0];q[axis]=sign;q[u]=s;q[v]=t;return point(part,q);};
    for(let j=0;j<=steps;j++)for(let i=0;i<=steps;i++) {
      const s=i/steps*2-1,t=j/steps*2-1;
      pos.push(at(s,t));
      const du=sub(at(s+.0001,t),at(s-.0001,t)),dv=sub(at(s,t+.0001),at(s,t-.0001));
      norm.push(unit(cross(du,dv)).map(c=>c*sign));
      uv.push([s*part.size[u]/(2*def.fabric.tile_m),t*part.size[v]/(2*def.fabric.tile_m)]);
    }
    for(let j=0;j<steps;j++)for(let i=0;i<steps;i++) {
      const a=first+j*(steps+1)+i,b=a+1,c=a+steps+2,d=a+steps+1;
      ind.push(...(sign===1?[a,b,c,a,c,d]:[a,c,b,a,d,c]));
    }
  }
  meshes.push({name:part.name,pos,norm,uv,ind,material:part.material});
}
function piping(name,points,radius=.0022) {
  const pos=[],norm=[],uv=[],ind=[],sides=6;
  for(let i=0;i<points.length;i++) {
    const tangent=unit(sub(points[(i+1)%points.length],points[(i+points.length-1)%points.length]));
    const u=unit(cross(tangent,Math.abs(tangent[1])>.9?[1,0,0]:[0,1,0])),v=cross(tangent,u);
    for(let j=0;j<sides;j++) {
      const a=j*2*Math.PI/sides,n=u.map((c,k)=>c*Math.cos(a)+v[k]*Math.sin(a));
      pos.push(points[i].map((c,k)=>c+radius*n[k]));norm.push(n);uv.push([i/10,j/sides]);
      const a0=i*sides+j,b=i*sides+(j+1)%sides,c=((i+1)%points.length)*sides+(j+1)%sides,d=((i+1)%points.length)*sides+j;
      ind.push(a0,b,c,a0,c,d);
    }
  }
  meshes.push({name,pos,norm,uv,ind,material:1});
}
for(const part of def.parts) {
  pillow(part);
  // A real raised welt around each arm's front cap and the back's upper/outer panel.
  if(part.arm || part.back || part.seat) {
    const axis=part.arm?0:part.back?2:1;
    const slice=part.seat?-.65:part.back?-.92:Math.sign(part.center[0])*.68;
    const u=(axis+1)%3,v=(axis+2)%3,p=part.power;
    const r=(1-Math.abs(slice)**p)**(1/p),points=[];
    for(let i=0;i<160;i++) {
      const a=i*2*Math.PI/160,q=[0,0,0];q[axis]=slice;
      q[u]=r*signedPow(Math.cos(a),2/p);q[v]=r*signedPow(Math.sin(a),2/p);
      points.push(point(part,q));
    }
    piping(`${part.name}_Welt`,points,part.seat?.0015:.0022);
  }
}
// Bake an exact, ground-centered 2.30 x .77 x .99 m bounding box, including the welts.
const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
const scale=def.dimensions_m.map((v,i)=>v/(hi[i]-lo[i]));
for(const m of meshes) {
  m.pos=m.pos.map(p=>p.map((v,i)=>(v-(i===1?lo[i]:(lo[i]+hi[i])/2))*scale[i]));
  m.norm=m.norm.map(n=>unit(n.map((v,i)=>v/scale[i])));
}
// Reject malformed geometry before writing either the GLB or its installable archive.
for(const m of meshes) {
  if(m.pos.length!==m.norm.length || m.pos.length!==m.uv.length || m.ind.length%3) throw Error(`Invalid attributes: ${m.name}`);
  if([...m.pos.flat(),...m.norm.flat(),...m.uv.flat()].some(v=>!Number.isFinite(v))) throw Error(`Non-finite geometry: ${m.name}`);
  if(m.ind.some(i=>!Number.isInteger(i)||i<0||i>=m.pos.length)) throw Error(`Invalid index: ${m.name}`);
  for(let i=0;i<m.ind.length;i+=3) {
    const [a,b,c]=m.ind.slice(i,i+3).map(j=>m.pos[j]);
    if(Math.hypot(...cross(sub(b,a),sub(c,a)))<1e-12) throw Error(`Degenerate triangle: ${m.name}`);
  }
}

const gltf={asset:{version:'2.0',generator:'Homeform upholstered furniture builder'},scene:0,scenes:[{nodes:[0]}],
  nodes:[{name:def.name,children:[]}],meshes:[],materials:[
    {name:'Charcoal woven upholstery',pbrMetallicRoughness:{baseColorTexture:{index:0},metallicFactor:0,roughnessFactor:def.fabric.roughness},normalTexture:{index:1,scale:.3}},
    {name:'Dark fabric seam welt',pbrMetallicRoughness:{baseColorTexture:{index:0},baseColorFactor:[.72,.72,.72,1],metallicFactor:0,roughnessFactor:1}},
    {name:'Recessed black feet',pbrMetallicRoughness:{baseColorFactor:[.012,.012,.012,1],metallicFactor:0,roughnessFactor:.85}}
  ],textures:[{source:0,sampler:0},{source:1,sampler:0}],samplers:[{magFilter:9729,minFilter:9987,wrapS:10497,wrapT:10497}],images:[],buffers:[],bufferViews:[],accessors:[],
  extras:{dimensions_m:def.dimensions_m,origin:'floor center',front:'+Z',accuracy:def.accuracy,reference:def.reference,homeform_properties:def.properties}};
const chunks=[];let length=0;
function view(bytes,target) {
  const pad=(4-length%4)%4;if(pad){chunks.push(Buffer.alloc(pad));length+=pad;}
  const id=gltf.bufferViews.length;
  gltf.bufferViews.push({buffer:0,byteOffset:length,byteLength:bytes.length,...(target?{target}:{})});chunks.push(bytes);length+=bytes.length;return id;
}
function acc(values,type) {
  const isIndex=type==='SCALAR',count=isIndex?values.length:values.length,flat=isIndex?values:values.flat();
  const bytes=Buffer.alloc(flat.length*4);flat.forEach((v,i)=>isIndex?bytes.writeUInt32LE(v,i*4):bytes.writeFloatLE(v,i*4));
  const a={bufferView:view(bytes,isIndex?34963:34962),componentType:isIndex?5125:5126,count,type};
  if(type==='VEC3'){a.min=[0,1,2].map(i=>Math.min(...values.map(v=>v[i])));a.max=[0,1,2].map(i=>Math.max(...values.map(v=>v[i])));}
  gltf.accessors.push(a);return gltf.accessors.length-1;
}
for(const m of meshes) {
  const primitive={attributes:{POSITION:acc(m.pos,'VEC3'),NORMAL:acc(m.norm,'VEC3'),TEXCOORD_0:acc(m.uv,'VEC2')},indices:acc(m.ind,'SCALAR'),material:m.material};
  const mesh=gltf.meshes.length;gltf.meshes.push({name:m.name,primitives:[primitive]});
  gltf.nodes[0].children.push(gltf.nodes.length);gltf.nodes.push({name:m.name,mesh});
}
for(const [i,bytes] of textures().entries())gltf.images.push({name:i?'Fabric micro normal':'Fabric woven charcoal',bufferView:view(bytes),mimeType:'image/png'});
gltf.buffers=[{byteLength:length}];
let json=Buffer.from(JSON.stringify(gltf));json=Buffer.concat([json,Buffer.alloc((4-json.length%4)%4,32)]);
let bin=Buffer.concat(chunks);bin=Buffer.concat([bin,Buffer.alloc((4-bin.length%4)%4)]);
const header=Buffer.alloc(12),jh=Buffer.alloc(8),bh=Buffer.alloc(8);
header.write('glTF');header.writeUInt32LE(2,4);header.writeUInt32LE(28+json.length+bin.length,8);
jh.writeUInt32LE(json.length);jh.write('JSON',4);bh.writeUInt32LE(bin.length);bh.write('BIN\0',4);
const glb=Buffer.concat([header,jh,json,bh,bin]),file=`models/${def.id}.glb`;
save(file,glb);
const catalog={format:'homeform-model-pack-v1',id:'homeform-lounge',version:'1.1.0',name:'柔弧布面沙發家具套件',models:[{
  id:def.id,name:def.name,file,dimensions_m:def.dimensions_m,sha256:createHash('sha256').update(glb).digest('hex'),accuracy:'visual approximation',properties:def.properties
}]};
const catalogBytes=Buffer.from(JSON.stringify(catalog,null,2)+'\n');if(!modelOnly)save('catalog.json',catalogBytes);
// ZIP contains data only; rebuild scripts stay in the repository (installer whitelist).
function zip(entries) {
  const local=[],central=[];let offset=0;
  for(const [name,data] of entries) {
    const n=Buffer.from(name),compressed=deflateRawSync(data,{level:9}),crc=crc32(data);
    const h=Buffer.alloc(30);h.writeUInt32LE(0x04034b50);h.writeUInt16LE(20,4);h.writeUInt16LE(0x800,6);h.writeUInt16LE(8,8);h.writeUInt16LE(0x5021,12);
    h.writeUInt32LE(crc,14);h.writeUInt32LE(compressed.length,18);h.writeUInt32LE(data.length,22);h.writeUInt16LE(n.length,26);
    local.push(h,n,compressed);
    const c=Buffer.alloc(46);c.writeUInt32LE(0x02014b50);c.writeUInt16LE(20,4);c.writeUInt16LE(20,6);c.writeUInt16LE(0x800,8);c.writeUInt16LE(8,10);c.writeUInt16LE(0x5021,14);
    c.writeUInt32LE(crc,16);c.writeUInt32LE(compressed.length,20);c.writeUInt32LE(data.length,24);c.writeUInt16LE(n.length,28);c.writeUInt32LE(offset,42);central.push(c,n);
    offset+=h.length+n.length+compressed.length;
  }
  const cd=Buffer.concat(central),end=Buffer.alloc(22);end.writeUInt32LE(0x06054b50);end.writeUInt16LE(entries.length,8);end.writeUInt16LE(entries.length,10);end.writeUInt32LE(cd.length,12);end.writeUInt32LE(offset,16);
  return Buffer.concat([...local,cd,end]);
}
const readme=Buffer.from(fs.readFileSync(path.join(pack,'README.md'),'utf8').replace(/\r\n/g,'\n'));
if(!modelOnly)save(`Homeform-Lounge-${catalog.version}.zip`,zip([['catalog.json',catalogBytes],[file,glb],['source/sofa-230.json',Buffer.from(JSON.stringify(def,null,2)+'\n')],['README.md',readme]]));
const report={dimensions_m:def.dimensions_m,triangles:meshes.reduce((s,m)=>s+m.ind.length/3,0),mesh_parts:meshes.length,embedded_textures:gltf.images.length,glb_bytes:glb.length,sha256:catalog.models[0].sha256};
save('build-info.json',JSON.stringify(report,null,2)+'\n');
console.log(`${check?'Verified':'Built'} sofa GLB${modelOnly?'':' + installable ZIP'}\n${JSON.stringify(report,null,2)}`);
