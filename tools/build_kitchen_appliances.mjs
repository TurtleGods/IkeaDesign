// Countertop kettle and oven for the lounge pack.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
import {boxMesh} from './solid_parts.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const check=process.argv.includes('--check');
const sub=(a,b)=>a.map((v,i)=>v-b[i]),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
// glTF colour factors are linear.
const palette={
  white:{name:'Gloss white enamel',pbrMetallicRoughness:{baseColorFactor:[.86,.86,.84,1],metallicFactor:0,roughnessFactor:.25}},
  chrome:{name:'Polished chrome',pbrMetallicRoughness:{baseColorFactor:[.80,.82,.84,1],metallicFactor:.3,roughnessFactor:.15}},
  body:{name:'Matte black steel',pbrMetallicRoughness:{baseColorFactor:[.028,.028,.03,1],metallicFactor:0,roughnessFactor:.55}},
  trim:{name:'Black trim',pbrMetallicRoughness:{baseColorFactor:[.012,.012,.013,1],metallicFactor:0,roughnessFactor:.35}},
  glass:{name:'Smoked door glass',pbrMetallicRoughness:{baseColorFactor:[.05,.052,.055,1],metallicFactor:0,roughnessFactor:.12}},
  display:{name:'Dark display',pbrMetallicRoughness:{baseColorFactor:[.03,.07,.10,1],metallicFactor:0,roughnessFactor:.2}}
};
const names=Object.keys(palette),box=(name,size,center,material)=>boxMesh(name,size,center,names.indexOf(material));
// A capped cylinder between two points.
function rod(name,a,b,r,material,segments=24){
  const t=unit(sub(b,a)),u=unit(cross(t,Math.abs(t[1])>.9?[1,0,0]:[0,1,0])),v=cross(t,u),pos=[],norm=[],uv=[],ind=[];
  for(const p of [a,b])for(let j=0;j<segments;j++){const angle=j*Math.PI*2/segments,n=u.map((c,k)=>c*Math.cos(angle)+v[k]*Math.sin(angle));pos.push(p.map((c,k)=>c+r*n[k]));norm.push(n);uv.push([j/segments,0]);}
  for(let j=0;j<segments;j++){const k=(j+1)%segments;ind.push(j,k,k+segments,j,k+segments,j+segments);}
  for(const [p,sign]of [[a,-1],[b,1]]){
    const first=pos.length;
    for(let j=0;j<segments;j++){const angle=j*Math.PI*2/segments;pos.push(p.map((c,k)=>c+r*(u[k]*Math.cos(angle)+v[k]*Math.sin(angle))));norm.push(t.map(c=>c*sign));uv.push([.5,.5]);}
    for(let j=1;j<segments-1;j++)ind.push(...(sign>0?[first,first+j,first+j+1]:[first,first+j+1,first+j]));
  }
  return {name,pos,norm,uv,ind,material:names.indexOf(material)};
}
// A profile of [radius,height] points, bottom to top, turned around the Y axis through (cx,cz).
function lathe(name,profile,material,cx=0,cz=0,segments=40){
  const pos=[],norm=[],uv=[],ind=[],rows=profile.length;
  for(let i=0;i<rows;i++){
    const [r,y]=profile[i],a=profile[Math.max(0,i-1)],b=profile[Math.min(rows-1,i+1)],slope=unit([b[1]-a[1],a[0]-b[0]]);
    for(let j=0;j<=segments;j++){const angle=j*Math.PI*2/segments,c=Math.cos(angle),s=Math.sin(angle);
      pos.push([cx+r*c,y,cz+r*s]);norm.push(unit([slope[0]*c,slope[1],slope[0]*s]));uv.push([j/segments,i/(rows-1)]);}
  }
  for(let i=0;i<rows-1;i++)for(let j=0;j<segments;j++){const a=i*(segments+1)+j,b=a+segments+1;ind.push(a,b,a+1,a+1,b,b+1);}
  return {name,pos,norm,uv,ind,material:names.indexOf(material)};
}
const builders={
  // The spout points to -X and the handle to +X.
  'kettle-white-23'(def){
    const [w,h,d]=def.size_m,r=d/2,spout=.014,left=r+.010,gripX=w-left-.009;
    return [
      ...[0,120,240].map(a=>{const t=a*Math.PI/180,x=.055*Math.cos(t),z=.055*Math.sin(t);return rod(`ChromeFoot_${a}`,[x,0,z],[x,.012,z],.012,'chrome',16);}),
      lathe('ChromeBase',[[0,.01],[r*.90,.01],[r*.93,.02],[r*.96,.048]],'chrome'),
      lathe('WhiteBody',[[r*.96,.048],[r,.058],[r*.985,.09],[r*.93,.14],[r*.84,.19],[r*.76,.218]],'white'),
      lathe('WhiteLid',[[r*.76,.218],[r*.74,.232],[r*.64,.25],[r*.46,.264],[r*.24,.272],[0,h]],'white'),
      rod('ChromeSpout',[-r*.62,.178,0],[-left+.0108,.214,0],spout,'chrome',20),
      rod('ChromeHandleTop',[r*.55,.212,0],[gripX-.003,.204,0],.009,'chrome',16),
      rod('ChromeHandleGrip',[gripX-.003,.208,0],[gripX,.105,0],.009,'chrome',16),
      rod('ChromeLever',[r*.9,.03,0],[r+.016,.034,0],.005,'chrome',12)
    ];
  },
  // The door faces +Z; its bar handle stands proud of the body.
  'oven-black-46'(def){
    const [w,h,depth]=def.size_m,d=def.body_depth_m,back=-depth/2,front=back+d,grip=depth/2,base=.05,feet=.008,bodyH=h-base,midY=base+bodyH/2;
    const barY=h-.03,controls=base+.05;
    return [
      ...[-1,1].flatMap(x=>[-1,1].map(z=>rod(`BlackFoot_${x>0?'R':'L'}${z>0?'F':'B'}`,[x*(w/2-.04),0,z>0?front-.05:back+.05],[x*(w/2-.04),feet,z>0?front-.05:back+.05],.014,'trim',16))),
      box('BlackBase',[w-.006,base-feet-.006,d-.01],[0,feet+(base-feet-.006)/2,back+(d-.01)/2+.005],'trim'),
      box('BlackVentStrip',[.13,.008,.002],[0,feet+.018,front+.001],'body'),
      box('BlackBody',[w,bodyH,d-.03],[0,midY,back+(d-.03)/2],'body'),
      box('BlackDoor',[w-.016,bodyH-.008,.012],[0,midY,front-.024],'body'),
      box('BlackWindowFrame',[w-.10,.105,.002],[0,base+bodyH*.60,front-.017],'trim'),
      box('SmokedDoorWindow',[w-.12,.088,.002],[0,base+bodyH*.60,front-.016],'glass'),
      rod('ChromeHandleBar',[-w/2+.015,barY,grip-.009],[w/2-.015,barY,grip-.009],.009,'chrome',20),
      ...[-1,1].map(x=>rod(`ChromeHandlePost_${x>0?'R':'L'}`,[x*(w/2-.03),barY,front-.018],[x*(w/2-.03),barY,grip-.009],.006,'chrome',16)),
      rod('BlackModeKnob',[-w/2+.085,controls,front-.018],[-w/2+.085,controls,front-.004],.016,'trim',28),
      box('BlackModeKnobGrip',[.034,.012,.008],[-w/2+.085,controls,front-.002],'body'),
      box('DarkDisplay',[.085,.016,.002],[0,controls,front-.017],'display'),
      rod('BlackButton',[w/2-.14,controls,front-.018],[w/2-.14,controls,front-.015],.009,'trim',20),
      rod('ChromeDialRing',[w/2-.075,controls,front-.018],[w/2-.075,controls,front-.01],.019,'chrome',32),
      rod('BlackDialFace',[w/2-.075,controls,front-.01],[w/2-.075,controls,front-.006],.015,'trim',32)
    ];
  }
};
for(const [id,build]of Object.entries(builders)){
  const def=JSON.parse(fs.readFileSync(path.join(pack,`source/${id}.json`),'utf8')),meshes=build(def);
  const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
  for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
  const origin=[(lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2];
  for(const m of meshes)m.pos=m.pos.map(p=>p.map((v,i)=>v-origin[i]));
  def.dimensions_m=hi.map((v,i)=>Math.round((v-lo[i])*1e6)/1e6);
  const flat=png(1,1,Buffer.from([128,128,255])),bytes=encodeGlb(def,meshes,Object.values(palette),[flat,flat]),dest=path.join(pack,`models/${id}.glb`);
  if(check){if(!fs.existsSync(dest)||!fs.readFileSync(dest).equals(bytes))throw Error(`Outdated ${id}`);}else fs.writeFileSync(dest,bytes);
  console.log(`${check?'Verified':'Built'} ${id}.glb (${bytes.length} bytes), ${def.dimensions_m.join(' x ')} m`);
}
