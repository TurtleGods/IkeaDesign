// Countertop microwave: black body on four feet, windowed door with a chrome bar handle, control column with a dial.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
import {boxMesh} from './solid_parts.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/microwave-black-47.json'),'utf8'));
const check=process.argv.includes('--check'),meshes=[];
const sub=(a,b)=>a.map((v,i)=>v-b[i]),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
// glTF colour factors are linear.
const palette={
  body:{name:'Matte black steel',pbrMetallicRoughness:{baseColorFactor:[.028,.028,.03,1],metallicFactor:0,roughnessFactor:.55}},
  trim:{name:'Black door frame',pbrMetallicRoughness:{baseColorFactor:[.012,.012,.013,1],metallicFactor:0,roughnessFactor:.35}},
  glass:{name:'Smoked door glass',pbrMetallicRoughness:{baseColorFactor:[.05,.052,.055,1],metallicFactor:0,roughnessFactor:.12}},
  chrome:{name:'Polished chrome',pbrMetallicRoughness:{baseColorFactor:[.80,.82,.84,1],metallicFactor:.3,roughnessFactor:.15}},
  display:{name:'Dark display',pbrMetallicRoughness:{baseColorFactor:[.03,.07,.10,1],metallicFactor:0,roughnessFactor:.2}}
};
const names=Object.keys(palette),box=(name,size,center,material)=>meshes.push(boxMesh(name,size,center,names.indexOf(material)));
// A capped cylinder between two points.
function rod(name,a,b,r,material,segments=32){
  const t=unit(sub(b,a)),u=unit(cross(t,Math.abs(t[1])>.9?[1,0,0]:[0,1,0])),v=cross(t,u),pos=[],norm=[],uv=[],ind=[];
  for(const p of [a,b])for(let j=0;j<segments;j++){const angle=j*Math.PI*2/segments,n=u.map((c,k)=>c*Math.cos(angle)+v[k]*Math.sin(angle));pos.push(p.map((c,k)=>c+r*n[k]));norm.push(n);uv.push([j/segments,0]);}
  for(let j=0;j<segments;j++){const k=(j+1)%segments;ind.push(j,k,k+segments,j,k+segments,j+segments);}
  for(const [p,sign]of [[a,-1],[b,1]]){
    const first=pos.length;
    for(let j=0;j<segments;j++){const angle=j*Math.PI*2/segments;pos.push(p.map((c,k)=>c+r*(u[k]*Math.cos(angle)+v[k]*Math.sin(angle))));norm.push(t.map(c=>c*sign));uv.push([.5,.5]);}
    for(let j=1;j<segments-1;j++)ind.push(...(sign>0?[first,first+j,first+j+1]:[first,first+j+1,first+j]));
  }
  meshes.push({name,pos,norm,uv,ind,material:names.indexOf(material)});
}
const [w,h,depth]=def.size_m,d=def.body_depth_m,feet=.02,bodyH=h-feet,midY=feet+bodyH/2,back=-depth/2,front=back+d,grip=depth/2;
box('BlackBody',[w,bodyH,d-.012],[0,midY,back+(d-.012)/2],'body');
for(const x of [-w/2+.045,w/2-.045])for(const z of [back+.05,front-.06])rod(`BlackFoot_${x>0?'R':'L'}${z>0?'F':'B'}`,[x,0,z],[x,feet,z],.016,'trim',20);
// Door on the left, control column on the right.
const panel=.105,door=w-panel,doorX=-w/2+door/2,panelX=w/2-panel/2;
box('BlackDoor',[door-.004,bodyH-.006,.012],[doorX,midY,front-.006],'trim');
box('BlackWindowFrame',[door-.07,bodyH-.10,.002],[doorX-.008,midY+.012,front+.001],'body');
box('SmokedDoorWindow',[door-.10,bodyH-.13,.002],[doorX-.008,midY+.012,front+.002],'glass');
box('BlackControlPanel',[panel-.002,bodyH-.006,.012],[panelX,midY,front-.006],'body');
// Bar handle: 40 mm proud of the door, on its opening edge.
const handleX=-w/2+door-.022,top=feet+bodyH-.035,bottom=feet+.07;
rod('ChromeHandleBar',[handleX,bottom,grip-.006],[handleX,top,grip-.006],.006,'chrome',20);
for(const y of [bottom+.012,top-.012])rod(`ChromeHandlePost_${y>midY?'Top':'Bottom'}`,[handleX,y,front],[handleX,y,grip-.006],.005,'chrome',16);
box('DarkDisplay',[.052,.04,.002],[panelX,feet+bodyH-.065,front+.001],'display');
for(const y of [midY+.012,midY-.022])rod(`BlackButton_${y>midY?1:2}`,[panelX,y,front],[panelX,y,front+.003],.009,'trim',20);
rod('ChromeDialRing',[panelX,feet+.065,front],[panelX,feet+.065,front+.008],.02,'chrome',36);
rod('BlackDialFace',[panelX,feet+.065,front+.008],[panelX,feet+.065,front+.012],.016,'trim',36);
const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
const origin=[(lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2];
for(const m of meshes)m.pos=m.pos.map(p=>p.map((v,i)=>v-origin[i]));
def.dimensions_m=hi.map((v,i)=>Math.round((v-lo[i])*1e6)/1e6);
const flat=png(1,1,Buffer.from([128,128,255])),bytes=encodeGlb(def,meshes,Object.values(palette),[flat,flat]),dest=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.existsSync(dest)||!fs.readFileSync(dest).equals(bytes))throw Error('Outdated microwave');}else fs.writeFileSync(dest,bytes);
console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes), ${def.dimensions_m.join(' x ')} m`);
