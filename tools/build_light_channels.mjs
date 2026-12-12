// Wall-wash light channels: one-metre extrusions whose length is set in the app through the item's width.
// The back (-Z) goes against the wall; RecessedWarmBulb is the LED strip and Glow* surfaces light up with it.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const check=process.argv.includes('--check');
// glTF colour factors are linear.
const palette={
  white:{name:'White painted profile',pbrMetallicRoughness:{baseColorFactor:[.82,.81,.78,1],metallicFactor:0,roughnessFactor:.75}},
  inner:{name:'White reflector',pbrMetallicRoughness:{baseColorFactor:[.90,.89,.86,1],metallicFactor:0,roughnessFactor:.6}},
  bulb:{name:'LED strip',pbrMetallicRoughness:{baseColorFactor:[1,.86,.62,1],metallicFactor:0,roughnessFactor:.5}}
};
const names=Object.keys(palette);
// A convex polygon of [z,y] points, counter-clockwise seen from +X, extruded along X.
function prism(name,points,material,length){
  const pos=[],norm=[],uv=[],ind=[],h=length/2,n=points.length;
  for(let i=0;i<n;i++){
    const [z0,y0]=points[i],[z1,y1]=points[(i+1)%n],l=Math.hypot(z1-z0,y1-y0),normal=[0,(z1-z0)/l*-1,(y1-y0)/l].map(v=>v||0),first=pos.length;
    // Edge direction (dz,dy) with the interior on its left: the outward normal is (dy,-dz) in (z,y).
    pos.push([-h,y0,z0],[h,y0,z0],[h,y1,z1],[-h,y1,z1]);for(let k=0;k<4;k++){norm.push(normal);uv.push([[0,0],[1,0],[1,1],[0,1]][k]);}
    ind.push(first,first+2,first+1,first,first+3,first+2);
  }
  for(const sign of [-1,1]){
    const first=pos.length;for(const [z,y]of points){pos.push([sign*h,y,z]);norm.push([sign,0,0]);uv.push([.5,.5]);}
    for(let i=1;i<n-1;i++)ind.push(...(sign>0?[first,first+i,first+i+1]:[first,first+i+1,first+i]));
  }
  return {name,pos,norm,uv,ind,material:names.indexOf(material)};
}
const merge=(name,parts)=>{const out={name,pos:[],norm:[],uv:[],ind:[],material:parts[0].material};for(const p of parts){const o=out.pos.length;out.pos.push(...p.pos);out.norm.push(...p.norm);out.uv.push(...p.uv);out.ind.push(...p.ind.map(i=>i+o));}return out;};
const rect=(name,z0,z1,y0,y1,material,l)=>prism(name,[[z0,y0],[z1,y0],[z1,y1],[z0,y1]].reverse(),material,l);
// A shell of the given thickness following a curve; inward is the side the thickness grows toward.
function shell(name,curve,thickness,material,l){
  const parts=[];
  for(let i=0;i<curve.length-1;i++){
    const [a,b]=[curve[i],curve[i+1]],d=[b[0]-a[0],b[1]-a[1]],len=Math.hypot(...d),off=[-d[1]/len*thickness,d[0]/len*thickness];
    parts.push(prism(name,[a,b,[b[0]+off[0],b[1]+off[1]],[a[0]+off[0],a[1]+off[1]]].reverse(),material,l));
  }
  return merge(name,parts);
}
const arc=(cz,cy,rz,ry,from,to,steps=16)=>Array.from({length:steps+1},(_,i)=>{const t=(from+(to-from)*i/steps)*Math.PI/180;return [cz+rz*Math.cos(t),cy+ry*Math.sin(t)];});
const profiles={
  // Small L channel screwed to the wall; the strip faces up.
  'l-channel'(l){return [rect('WhiteChannelBack',0,.003,0,.04,'white',l),rect('WhiteChannelBase',.003,.04,0,.004,'white',l),
    rect('WhiteChannelLip',.036,.04,.004,.04,'white',l),rect('GlowChannelFloor',.003,.036,.004,.005,'inner',l),rect('RecessedWarmBulb',.011,.029,.005,.008,'bulb',l)];},
  // Plastered-in fin bulging from the wall; the strip sits on its top edge and washes the wall above.
  'wall-curve'(l){return [rect('WhiteWallPlate',0,.003,0,.075,'white',l),rect('GlowWallPlate',0,.003,.075,.11,'inner',l),
    shell('WhiteCurvedFin',arc(0,.075,.05,.075,-90,0),.003,'white',l),rect('WhiteFinLedge',.003,.05,.072,.075,'white',l),
    rect('RecessedWarmBulb',.022,.04,.075,.078,'bulb',l)];},
  // Cove under the ceiling; light leaves through the slot beside the wall and runs down it.
  'down-corner'(l){const w=.1101,h=.0636;return [rect('WhiteCeilingPlate',0,w,h-.003,h,'white',l),rect('WhiteWallPlate',0,.003,0,h-.003,'white',l),
    shell('WhiteCoveCover',arc(w,0,w-.022,h-.003,180,90),-.003,'white',l),rect('GlowWashSlot',.003,.02,h-.006,h-.003,'inner',l),
    rect('RecessedWarmBulb',.05,.068,h-.006,h-.003,'bulb',l)];},
  // Concave cornice; the strip on the bottom ledge lights the curve and the ceiling.
  'up-corner'(l){const w=.0636,h=.1101;return [rect('WhiteWallPlate',0,.003,0,h,'white',l),rect('WhiteBottomLedge',.003,.03,0,.004,'white',l),
    rect('WhiteLedgeLip',.027,.03,.004,.016,'white',l),shell('GlowCoveReflector',arc(w,.016,w-.003,h-.016,180,90),-.003,'inner',l),
    rect('RecessedWarmBulb',.008,.024,.004,.007,'bulb',l)];}
};
for(const file of fs.readdirSync(path.join(pack,'source')).filter(f=>f.startsWith('light-channel-')).sort()){
  const def=JSON.parse(fs.readFileSync(path.join(pack,'source',file),'utf8')),meshes=profiles[def.profile](def.length_m);
  const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
  for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
  const origin=[(lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2];
  for(const m of meshes)m.pos=m.pos.map(p=>p.map((v,i)=>v-origin[i]));
  def.dimensions_m=hi.map((v,i)=>Math.round((v-lo[i])*1e6)/1e6);
  const strip=meshes.find(m=>m.name==='RecessedWarmBulb'),mid=[0,1,2].map(i=>(Math.min(...strip.pos.map(p=>p[i]))+Math.max(...strip.pos.map(p=>p[i])))/2);
  def.properties.light.position_ratio=[0,mid[1]/def.dimensions_m[1],mid[2]/def.dimensions_m[2]].map(v=>Math.round(v*1e6)/1e6);
  const flat=png(1,1,Buffer.from([128,128,255])),bytes=encodeGlb(def,meshes,Object.values(palette),[flat,flat]),dest=path.join(pack,`models/${def.id}.glb`);
  if(check){if(!fs.existsSync(dest)||!fs.readFileSync(dest).equals(bytes))throw Error(`Outdated ${def.id}`);}else fs.writeFileSync(dest,bytes);
  console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes), ${def.dimensions_m.join(' x ')} m`);
}
