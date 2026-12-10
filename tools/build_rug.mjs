// Thin flatwoven rug with three panels of alternating offset stripes.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/rug-striped-240.json'),'utf8'));
const check=process.argv.includes('--check');
const w=1024,h=1440,color=Buffer.alloc(w*h*3),normal=Buffer.alloc(w*h*3);
let seed=2401706;
const noise=()=>{seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;return(seed>>>0)/4294967296;};
for(let y=0;y<h;y++)for(let x=0;x<w;x++){
  const u=x/(w-1),v=y/(h-1),column=Math.min(2,Math.floor(u*3));
  const wave=.065*Math.sin(u*25+v*12)+.025*Math.sin(u*91-v*5);
  const band=Math.floor(v*def.construction.stripe_pairs*2+wave);
  const black=((band+(column===1?1:0))%2+2)%2===0;
  const border=x<3||x>w-4||y<5||y>h-6;
  const base=border?[187,183,169]:black?[25,29,27]:[226,222,209];
  const fiber=(noise()-.5)*9+1.5*Math.sin(x*Math.PI)+2*Math.sin(y*Math.PI/2);
  const k=(y*w+x)*3;
  for(let c=0;c<3;c++)color[k+c]=Math.max(0,Math.min(255,base[c]+fiber));
  normal[k]=128+(noise()-.5)*5;normal[k+1]=128+8*Math.cos(y*Math.PI/2);normal[k+2]=255;
}
const [width,thickness,depth]=def.dimensions_m;
const outline=[];
const r=.003;
// Generate a rounded rectangle in correct perimeter order with exact outer extents.
for(const [cx,cz,start] of [[width/2-r,depth/2-r,0],[-width/2+r,depth/2-r,90],[-width/2+r,-depth/2+r,180],[width/2-r,-depth/2+r,270]])
  for(let i=0;i<8;i++){const a=(start+i*90/7)*Math.PI/180;outline.push([cx+r*Math.cos(a),cz+r*Math.sin(a)]);}
const pos=[[0,thickness-.0001,0]],norm=[[0,1,0]],uv=[[.5,.5]],ind=[];
for(const [x,z]of outline){pos.push([x,thickness,z]);norm.push([0,1,0]);uv.push([x/width+.5,z/depth+.5]);}
for(let i=0;i<outline.length;i++)ind.push(0,(i+1)%outline.length+1,i+1);
const side={name:'BoundWovenEdgesAndUnderside',pos:[],norm:[],uv:[],ind:[],material:1};
for(let i=0;i<outline.length;i++){
  const a=outline[i],b=outline[(i+1)%outline.length],first=side.pos.length;
  const dx=b[0]-a[0],dz=b[1]-a[1],len=Math.hypot(dx,dz),n=[dz/len,0,-dx/len];
  side.pos.push([a[0],0,a[1]],[b[0],0,b[1]],[b[0],thickness,b[1]],[a[0],thickness,a[1]]);
  side.norm.push(n,n,n,n);side.uv.push([0,0],[1,0],[1,1],[0,1]);side.ind.push(first,first+2,first+1,first,first+3,first+2);
}
const bottom=side.pos.length;side.pos.push([0,0,0]);side.norm.push([0,-1,0]);side.uv.push([.5,.5]);
for(const [x,z]of outline){side.pos.push([x,0,z]);side.norm.push([0,-1,0]);side.uv.push([0,0]);}
for(let i=0;i<outline.length;i++)side.ind.push(bottom,bottom+i+1,bottom+(i+1)%outline.length+1);
const meshes=[{name:'OffsetStripedFlatwovenTop',pos,norm,uv,ind,material:0},side];
const materials=[{name:'Black and ivory woven stripes',pbrMetallicRoughness:{baseColorTexture:{index:0},metallicFactor:0,roughnessFactor:1},normalTexture:{index:1,scale:.35}},
  {name:'Woven edge binding and underside',pbrMetallicRoughness:{baseColorFactor:[.21,.20,.18,1],metallicFactor:0,roughnessFactor:1}}];
const bytes=encodeGlb(def,meshes,materials,[png(w,h,color),png(w,h,normal)]);
const file=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.readFileSync(file).equals(bytes))throw Error('Outdated rug GLB');}
else {fs.mkdirSync(path.dirname(file),{recursive:true});fs.writeFileSync(file,bytes);}
console.log(`${check?'Verified':'Built'} ${path.basename(file)} (${bytes.length} bytes; 1.70 x 2.40 m, 6 mm)`);
