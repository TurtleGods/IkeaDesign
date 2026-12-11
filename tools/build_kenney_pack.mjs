// Convert the downloaded Kenney Furniture Kit 2.0 into a data-only Homeform pack.
import fs from 'node:fs';
import path from 'node:path';
import {createHash} from 'node:crypto';
import {fileURLToPath} from 'node:url';
import {zip} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const source=path.join(root,'kenney_furniture-kit'),out=path.join(root,'model-packs/kenney');
const check=process.argv.includes('--check');
fs.mkdirSync(path.join(out,'models'),{recursive:true});
function save(name,data){const p=path.join(out,name);if(check){if(!fs.readFileSync(p).equals(data))throw Error(`Outdated ${name}`);}else fs.writeFileSync(p,data);}
function transform(p,n){
  if(n.matrix){const m=n.matrix;return [0,1,2].map(i=>m[i]*p[0]+m[i+4]*p[1]+m[i+8]*p[2]+m[i+12]);}
  const s=n.scale??[1,1,1],q=n.rotation??[0,0,0,1],v=p.map((x,i)=>x*s[i]);
  const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
  const t=cross(q,v).map(x=>2*x),u=cross(q,t);
  return v.map((x,i)=>x+q[3]*t[i]+u[i]+(n.translation?.[i]??0));
}
function typeFor(n){
  if(/^(chair|stool|bench|lounge.*Chair)/.test(n))return 'chair';
  if(/^lounge/.test(n))return 'sofa';
  if(/^bed/.test(n))return 'bed';
  if(/^(table|sideTable|desk)/.test(n))return 'table';
  if(/^(bookcase|coatRack)/.test(n))return 'shelf';
  if(/^cabinetTelevision/.test(n))return 'tvstand';
  if(/^(cabinetBed|bathroomCabinet)/.test(n))return 'storage';
  if(/^kitchenCabinet|^kitchenBar/.test(n))return 'cabinet';
  if(/^lamp/.test(n))return 'lamp';
  if(/^rug/.test(n))return 'rug';
  return 'object';
}
const labels={chair:'椅子',sofa:'沙發',bed:'床',table:'桌子',shelf:'架子',tvstand:'電視櫃',storage:'收納櫃',cabinet:'廚櫃',lamp:'燈具',rug:'地毯',object:'配件'};
const entries=[],files=[];
for(const file of fs.readdirSync(path.join(source,'Models/GLTF format')).filter(f=>f.endsWith('.glb')).sort()){
  const name=path.basename(file,'.glb'),bytes=fs.readFileSync(path.join(source,'Models/GLTF format',file));
  const len=bytes.readUInt32LE(12),j=JSON.parse(bytes.subarray(20,20+len)),bin=bytes.subarray(28+len);
  const read=(index)=>{const a=j.accessors[index],v=j.bufferViews[a.bufferView],count={SCALAR:1,VEC2:2,VEC3:3,VEC4:4}[a.type];
    const size={5121:1,5123:2,5125:4,5126:4}[a.componentType];
    const fn={5121:'readUInt8',5123:'readUInt16LE',5125:'readUInt32LE',5126:'readFloatLE'}[a.componentType];
    return Array.from({length:a.count},(_,i)=>Array.from({length:count},(_,k)=>bin[fn]((v.byteOffset??0)+(a.byteOffset??0)+i*(v.byteStride??count*size)+k*size)));};
  const points=[],surfaces=[];
  function visit(index,parents=[]){const n=j.nodes[index],chain=[n,...parents];const world=p=>chain.reduce((v,node)=>transform(v,node),p);
    if(n.mesh!==undefined)for(const prim of j.meshes[n.mesh].primitives){const ps=read(prim.attributes.POSITION).map(world);points.push(...ps);
      const ids=prim.indices===undefined?ps.map((_,i)=>i):read(prim.indices).flat();
      if((prim.mode??4)===4)for(let i=0;i<ids.length;i+=3){const [a,b,c]=ids.slice(i,i+3).map(k=>ps[k]);if(!c)continue;
        if(Math.max(a[1],b[1],c[1])-Math.min(a[1],b[1],c[1])<.0001){const area=((b[2]-a[2])*(c[0]-a[0])-(b[0]-a[0])*(c[2]-a[2]))/2;if(area>0)surfaces.push({y:a[1],area,z:(a[2]+b[2]+c[2])/3});}}
    }for(const child of n.children??[])visit(child,chain);
  }
  const scene=j.scenes[j.scene??0];for(const i of scene.nodes)visit(i);
  const min=[0,1,2].map(i=>Math.min(...points.map(p=>p[i]))),max=[0,1,2].map(i=>Math.max(...points.map(p=>p[i])));
  // Kenney's source is half human scale (a dining chair is 0.47 units tall).
  const scale=2,dimensions=max.map((x,i)=>(x-min[i])*scale);
  if(dimensions.some(x=>x<=0))throw Error(`Degenerate model: ${name}`);
  const type=typeFor(name),sit=['chair','sofa','bed'].includes(type);
  const props={type,can_sit:sit};
  if(sit){
    const levels=new Map();for(const s of surfaces){const h=(s.y-min[1])*scale;
      const low=type==='bed'?.25:type==='sofa'?.3:/stoolBar/.test(name)?.55:.35;
      const high=type==='bed'?.65:type==='sofa'?.65:/stoolBar/.test(name)?.9:.65;
      if(h>=low&&h<=high){const key=Math.round(s.y*10000)/10000;levels.set(key,(levels.get(key)??0)+s.area);}}
    const best=[...levels].sort((a,b)=>b[1]-a[1])[0];
    const height=best?(best[0]-min[1])*scale:Math.min(.45,dimensions[1]*.6);
    Object.assign(props,{seat_height_ratio:Math.min(1,height/dimensions[1]),seat_back_ratio:type==='bed'?0:-.24,seat_width_ratio:type==='chair'?.72:.8,seat_depth_ratio:type==='bed'?.5:.74});
  }
  if(type==='lamp')props.light={enabled:true,kind:'omni',lumens:450,range_m:3,color_temperature_kelvin:3000,position_ratio:[0,.8,0]};
  const id='kenney-'+name.replace(/[A-Z]/g,c=>'-'+c.toLowerCase());
  j.nodes.push({name:'Homeform normalized root',children:scene.nodes,scale:[scale,scale,scale],translation:[-(min[0]+max[0])*scale/2,-min[1]*scale,-(min[2]+max[2])*scale/2]});
  scene.nodes=[j.nodes.length-1];j.extras={...j.extras,dimensions_m:dimensions,homeform_properties:props,source:'Kenney Furniture Kit 2.0 (CC0)'};
  const json=Buffer.from(JSON.stringify(j)),padded=Buffer.alloc((json.length+3)&~3,32);json.copy(padded);
  const header=Buffer.alloc(20);header.writeUInt32LE(0x46546c67);header.writeUInt32LE(2,4);header.writeUInt32LE(20+padded.length+bytes.length-20-len,8);header.writeUInt32LE(padded.length,12);header.writeUInt32LE(0x4e4f534a,16);
  const model=Buffer.concat([header,padded,bytes.subarray(20+len)]),dest=`models/${id}.glb`;
  save(dest,model);files.push([dest,model]);
  entries.push({id,name:`${labels[type]} · ${name}`,file:dest,dimensions_m:dimensions,sha256:createHash('sha256').update(model).digest('hex'),properties:props});
}
const catalog=Buffer.from(JSON.stringify({format:'homeform-model-pack-v1',id:'homeform-kenney',version:'1.0.0',name:'Kenney 通用家具套件',models:entries},null,2)+'\n');
save('catalog.json',catalog);
const license=fs.readFileSync(path.join(source,'License.txt'));save('LICENSE.txt',license);
const readme=fs.readFileSync(path.join(out,'README.md'));
const archive=zip([['catalog.json',catalog],...files,['LICENSE.txt',license],['README.md',readme]]);
save('Homeform-Kenney-1.0.0.zip',archive);save('Homeform-Kenney-1.0.0.zip.sha256',Buffer.from(createHash('sha256').update(archive).digest('hex')+'  Homeform-Kenney-1.0.0.zip\n'));
console.log(`${check?'Verified':'Built'} ${entries.length} models, ${entries.filter(e=>e.properties.can_sit).length} seats`);
