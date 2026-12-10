// Wood-look round top with four crossed, bevel-edged black metal legs.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/round-table-oak-105.json'),'utf8'));
const check=process.argv.includes('--check'),meshes=[];
const sub=(a,b)=>a.map((v,i)=>v-b[i]);
const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
const segments=def.construction.radial_segments;
function revolved(name,profile,material,top=false,bottom=false){
  const pos=[],norm=[],uv=[],ind=[];
  for(let j=0;j<profile.length;j++)for(let i=0;i<=segments;i++){
    const a=i*Math.PI*2/segments,[r,y]=profile[j],p0=profile[Math.max(0,j-1)],p1=profile[Math.min(profile.length-1,j+1)];
    const n=unit([p1[1]-p0[1],p0[0]-p1[0]]),x=r*Math.cos(a),z=r*Math.sin(a);
    pos.push([x,y,z]);norm.push([n[0]*Math.cos(a),n[1],n[0]*Math.sin(a)]);uv.push([x/1.05+.5,z/1.05+.5]);
    if(j<profile.length-1&&i<segments){const b=j*(segments+1)+i,c=b+segments+1;ind.push(b,c,b+1,b+1,c,c+1);}
  }
  for(const [enabled,j,sign] of [[top,profile.length-1,1],[bottom,0,-1]])if(enabled){
    const [r,y]=profile[j],first=pos.length;pos.push([0,y,0]);norm.push([0,sign,0]);uv.push([.5,.5]);
    for(let i=0;i<segments;i++){
      const a=i*Math.PI*2/segments,x=r*Math.cos(a),z=r*Math.sin(a);
      pos.push([x,y,z]);norm.push([0,sign,0]);uv.push([x/1.05+.5,z/1.05+.5]);
    }
    for(let i=0;i<segments;i++){const a=first+1+i,b=first+1+(i+1)%segments;ind.push(...(sign>0?[first,b,a]:[first,a,b]));}
  }
  meshes.push({name,pos,norm,uv,ind,material});
}
revolved('OakRoundTopAndSoftBevel',[[.525,.745],[.525,.748],[.5238,.7496],[.5222,.75]],0,true);
revolved('DarkTabletopEdgeAndUnderside',[[.523,.728],[.525,.730],[.525,.745]],1,false,true);
revolved('UnderTopMountingPlate',[[.306,.716],[.318,.719],[.318,.728]],1,true,true);
function beam(name,start,end,width=.045,depth=.025){
  const tangent=unit(sub(end,start)),u=unit(cross(tangent,[0,1,0])),v=cross(tangent,u);
  // An eight-sided section gives the rectangular steel strip a narrow bevel.
  const bevel=.003,w=width/2,d=depth/2;
  const section=[[-w+bevel,-d],[w-bevel,-d],[w,-d+bevel],[w,d-bevel],[w-bevel,d],[-w+bevel,d],[-w,d-bevel],[-w,-d+bevel]];
  const pos=[],norm=[],uv=[],ind=[];
  const world=(p,s)=>p.map((c,k)=>c+s[0]*u[k]+s[1]*v[k]);
  for(let j=0;j<section.length;j++){
    const a=section[j],b=section[(j+1)%section.length],normal=unit(u.map((c,k)=>(b[1]-a[1])*c-(b[0]-a[0])*v[k])),first=pos.length;
    pos.push(world(start,a),world(start,b),world(end,b),world(end,a));norm.push(normal,normal,normal,normal);uv.push([0,0],[1,0],[1,1],[0,1]);
    ind.push(first,first+1,first+2,first,first+2,first+3);
  }
  for(const [p,sign]of [[start,-1],[end,1]]){
    const first=pos.length;pos.push(p);norm.push(tangent.map(c=>c*sign));uv.push([.5,.5]);
    for(const s of section){pos.push(world(p,s));norm.push(tangent.map(c=>c*sign));uv.push([0,0]);}
    for(let j=0;j<section.length;j++){const a=first+1+j,b=first+1+(j+1)%section.length;ind.push(...(sign>0?[first,a,b]:[first,b,a]));}
  }
  const m={name,pos,norm,uv,ind,material:1};meshes.push(m);return m;
}
const legs=[];
for(const sx of [-1,1])for(const sz of [-1,1])
  legs.push(beam(`CrossedSteelLeg_${sx}_${sz}`,[sx*.29,.017,sz*.29],[-sx*.22,.716,-sz*.20]));
let minY=Infinity,maxX=0,maxZ=0;
for(const m of legs)for(const p of m.pos){minY=Math.min(minY,p[1]);maxX=Math.max(maxX,Math.abs(p[0]));maxZ=Math.max(maxZ,Math.abs(p[2]));}
for(const m of legs){
  m.pos=m.pos.map(p=>[p[0]*.31/maxX,p[1]-minY,p[2]*.31/maxZ]);
  m.norm=m.norm.map(n=>unit([n[0]/(.31/maxX),n[1],n[2]/(.31/maxZ)]));
}
function woodTextures(){
  const n=1024,color=Buffer.alloc(n*n*3),normal=Buffer.alloc(n*n*3);let seed=10575;
  const noise=()=>{seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;return(seed>>>0)/4294967296;};
  for(let y=0;y<n;y++)for(let x=0;x<n;x++){
    const u=x/(n-1),v=y/(n-1),warp=v*155+.65*Math.sin(u*5+v*2)+.15*Math.sin(u*17+v*8);
    const broad=5*Math.sin(v*31+.3*Math.sin(u*4))+3.5*Math.sin(v*83+u*.9);
    const fine=1.8*Math.sin(warp*Math.PI*2)+.8*Math.sin(warp*Math.PI*5);
    const pore=Math.max(0,Math.sin(warp*2.1+Math.sin(u*24))-.8)*7;
    const variation=broad+fine-pore+(noise()-.5)*5;
    const k=(y*n+x)*3;
    for(let c=0;c<3;c++)color[k+c]=Math.max(0,Math.min(255,def.finish.wood_srgb[c]+variation));
    normal[k]=128;normal[k+1]=128+3*Math.cos(warp*Math.PI*2);normal[k+2]=255;
  }
  return [png(n,n,color),png(n,n,normal)];
}
const materials=[
  {name:'Warm oak grain',pbrMetallicRoughness:{baseColorTexture:{index:0},metallicFactor:0,roughnessFactor:def.finish.wood_roughness},normalTexture:{index:1,scale:.2}},
  {name:'Satin black steel and dark edge',pbrMetallicRoughness:{baseColorFactor:[.012,.015,.014,1],metallicFactor:.65,roughnessFactor:def.finish.leg_roughness}}
];
// Validate measurements and geometry before export.
const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
for(const m of meshes){
  if(m.pos.length!==m.norm.length||m.pos.length!==m.uv.length||m.ind.some(i=>!Number.isInteger(i)||i<0||i>=m.pos.length))throw Error(`Invalid mesh ${m.name}`);
  for(const p of m.pos)for(let i=0;i<3;i++){if(!Number.isFinite(p[i]))throw Error('Non-finite vertex');lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
  for(let i=0;i<m.ind.length;i+=3){const [a,b,c]=m.ind.slice(i,i+3).map(j=>m.pos[j]);if(Math.hypot(...cross(sub(b,a),sub(c,a)))<1e-12)throw Error(`Degenerate triangle ${m.name}`);}
}
if(hi.some((v,i)=>Math.abs(v-lo[i]-def.dimensions_m[i])>1e-7)||Math.abs(lo[1])>1e-7)throw Error('Table bounds must be 1.05 x .75 x 1.05 m with a floor origin');
const bytes=encodeGlb(def,meshes,materials,woodTextures()),dest=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.readFileSync(dest).equals(bytes))throw Error('Outdated round table GLB');}
else{fs.mkdirSync(path.dirname(dest),{recursive:true});fs.writeFileSync(dest,bytes);}
console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes, ${meshes.reduce((s,m)=>s+m.ind.length/3,0)} triangles)`);
