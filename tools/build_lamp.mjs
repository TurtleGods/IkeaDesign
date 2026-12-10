// Hollow blue metal shade, folded arm, conical foot, cable and a downward emitter.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/floor-lamp-blue-182.json'),'utf8'));
const check=process.argv.includes('--check'),meshes=[];
const sub=(a,b)=>a.map((v,i)=>v-b[i]);
const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
function lathe(name,profile,center,material,segments=64){
  const pos=[],norm=[],uv=[],ind=[];
  for(let j=0;j<profile.length;j++)for(let i=0;i<=segments;i++){
    const a=i*Math.PI*2/segments,[r,y]=profile[j],p0=profile[Math.max(0,j-1)],p1=profile[Math.min(profile.length-1,j+1)];
    const n=unit([p1[1]-p0[1],p0[0]-p1[0]]);
    pos.push([center[0]+r*Math.cos(a),center[1]+y,center[2]+r*Math.sin(a)]);norm.push([n[0]*Math.cos(a),n[1],n[0]*Math.sin(a)]);uv.push([i/segments,j/(profile.length-1)]);
    if(j<profile.length-1&&i<segments){const b=j*(segments+1)+i,c=b+segments+1;ind.push(b,c,b+1,b+1,c,c+1);}
  }
  meshes.push({name,pos,norm,uv,ind,material});
}
function tube(name,points,radius,material,sides=16){
  const pos=[],norm=[],uv=[],ind=[];
  for(let i=0;i<points.length;i++){
    const t=unit(sub(points[Math.min(i+1,points.length-1)],points[Math.max(0,i-1)]));
    const u=unit(cross(t,Math.abs(t[1])>.9?[1,0,0]:[0,1,0])),v=cross(t,u);
    for(let j=0;j<sides;j++){
      const a=j*Math.PI*2/sides,n=u.map((c,k)=>c*Math.cos(a)+v[k]*Math.sin(a));
      pos.push(points[i].map((c,k)=>c+radius*n[k]));norm.push(n);uv.push([j/sides,i]);
      if(i<points.length-1){const a0=i*sides+j,b=i*sides+(j+1)%sides,c=(i+1)*sides+(j+1)%sides,d=(i+1)*sides+j;ind.push(a0,b,c,a0,c,d);}
    }
  }
  meshes.push({name,pos,norm,uv,ind,material});
}
lathe('BlueConicalBase',[[.001,0],[.13,0],[.14,.006],[.14,.014],[.12,.032],[.026,.105],[.009,.125],[.0075,.145]],[0,0,0],0);
tube('BlueVerticalStem',[[0,.12,0],[0,1.8125,0]],.0075,0,24);
tube('BlueHorizontalArm',[[0,1.8125,0],[-def.arm_reach_m,1.8125,0]],.0075,0,24);
tube('BlueShadeNeck',[[-.39,1.8125,0],[-.39,1.746,0]],.0075,0,24);
lathe('BlueOuterShade',[[.08,1.64],[.078,1.646],[.014,1.743],[.01,1.753],[.0075,1.763]],[-.39,0,0],0);
// Inner surface faces inward; no solid cap blocks the opening or the bulb.
lathe('WhiteShadeInterior',[[.008,1.751],[.012,1.742],[.0765,1.644],[.078,1.64]],[-.39,0,0],1);
lathe('RolledShadeRim',[[.078,1.64],[.078,1.638],[.080,1.638],[.08,1.64]],[-.39,0,0],0);
lathe('RecessedWarmBulb',[[.001,1.666],[.014,1.666],[.019,1.675],[.012,1.692],[.001,1.699]],[-.39,0,0],2,32);
const cable=[];for(let i=0;i<=40;i++){const t=i/40;cable.push([.125+.20*t,.0035,-.009-.024*Math.sin(t*Math.PI/2)]);}
tube('BlackPowerCable',cable,.0018,3,8);
tube('BlackCablePlug',[[.323,.004,-.033],[.336,.004,-.033]],.004,3,8);
const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
const center=lo.map((v,i)=>i===1?v:(v+hi[i])/2);
for(const m of meshes)m.pos=m.pos.map(p=>p.map((v,i)=>v-center[i]));
def.dimensions_m=hi.map((v,i)=>Math.round((v-lo[i])*1e7)/1e7);
def.properties.light.position_ratio=[(-.39-center[0])/def.dimensions_m[0],1.633/def.dimensions_m[1],0];
const materials=[
  {name:'Gloss blue enamel',pbrMetallicRoughness:{baseColorFactor:[.012,.115,.37,1],metallicFactor:.45,roughnessFactor:.23}},
  {name:'Pale reflector interior',pbrMetallicRoughness:{baseColorFactor:[.8,.82,.78,1],metallicFactor:.10,roughnessFactor:.3},doubleSided:true},
  {name:'Warm bulb diffuser',pbrMetallicRoughness:{baseColorFactor:[1,.80,.48,1],metallicFactor:0,roughnessFactor:.4}},
  {name:'Black power cable',pbrMetallicRoughness:{baseColorFactor:[.012,.013,.015,1],metallicFactor:0,roughnessFactor:.75}}
];
const flat=png(1,1,Buffer.from([128,128,255]));
const bytes=encodeGlb(def,meshes,materials,[flat,flat]),dest=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.readFileSync(dest).equals(bytes))throw Error('Outdated floor lamp GLB');}
else{fs.mkdirSync(path.dirname(dest),{recursive:true});fs.writeFileSync(dest,bytes);}
console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes), height ${def.dimensions_m[1]} m`);
