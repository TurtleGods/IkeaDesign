// Open-backed white TV bench: two 74 cm bays, central divider and short feet.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/tv-stand-white-160.json'),'utf8'));
const check=process.argv.includes('--check'),meshes=[];
function box(name,size,center,material=0){
  const faces=[[[0,0,1],[[-1,-1,1],[1,-1,1],[1,1,1],[-1,1,1]]],[[0,0,-1],[[1,-1,-1],[-1,-1,-1],[-1,1,-1],[1,1,-1]]],
    [[1,0,0],[[1,-1,1],[1,-1,-1],[1,1,-1],[1,1,1]]],[[-1,0,0],[[-1,-1,-1],[-1,-1,1],[-1,1,1],[-1,1,-1]]],
    [[0,1,0],[[-1,1,1],[1,1,1],[1,1,-1],[-1,1,-1]]],[[0,-1,0],[[-1,-1,-1],[1,-1,-1],[1,-1,1],[-1,-1,1]]]];
  const pos=[],norm=[],uv=[],ind=[];
  for(const [n,points]of faces){const first=pos.length;for(const p of points){pos.push(p.map((v,i)=>v*size[i]/2+center[i]));norm.push(n);uv.push([0,0]);}ind.push(first,first+1,first+2,first,first+2,first+3);}
  meshes.push({name,pos,norm,uv,ind,material});
}
// The 36 cm exterior height and 10 cm legs leave 26 cm for panels and openings.
box('WhiteTopPanel',[1.60,.06,.35],[0,.33,0]);
box('WhiteBottomShelf',[1.52,.04,.35],[0,.12,0]);
for(const side of [-1,1]){
  box(`WhiteSidePanel_${side}`,[.04,.26,.35],[side*.78,.23,0]);
  for(const z of [-.145,.145])box(`ShortSideFoot_${side}_${z}`,[.04,.10,.06],[side*.78,.05,z]);
}
box('CentralShelfDivider',[.04,.16,.35],[0,.22,0]);
box('CenterSupportFoot',[.04,.10,.08],[0,.05,0]);
const materials=[{name:'Warm white painted board',pbrMetallicRoughness:{baseColorFactor:[.84,.85,.81,1],metallicFactor:0,roughnessFactor:.72}}];
const neutral=png(1,1,Buffer.from([128,128,255])),bytes=encodeGlb(def,meshes,materials,[neutral,neutral]),dest=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.readFileSync(dest).equals(bytes))throw Error('Outdated TV stand');}else{fs.mkdirSync(path.dirname(dest),{recursive:true});fs.writeFileSync(dest,bytes);}
console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes)`);
