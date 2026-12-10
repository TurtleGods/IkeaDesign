// A continuous, waisted bent-plywood shell and two bent tubular steel side frames.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/shell-chair-oak-52.json'),'utf8'));
const check=process.argv.includes('--check'),meshes=[];
const sub=(a,b)=>a.map((v,i)=>v-b[i]),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
// t, height, depth, half-width. Cubic interpolation gives a continuous seat/back bend.
const profile=[[0,.44,.225,.177],[.12,.435,.174,.224],[.30,.429,.015,.215],[.43,.435,-.14,.184],[.51,.463,-.19,.137],[.60,.535,-.203,.135],[.73,.648,-.22,.198],[.86,.756,-.241,.224],[.95,.826,-.245,.208],[1,.846,-.237,.167]];
function interpolate(t,k){
  let i=0;while(i<profile.length-2&&t>profile[i+1][0])i++;
  const p0=profile[Math.max(0,i-1)],p1=profile[i],p2=profile[i+1],p3=profile[Math.min(profile.length-1,i+2)];
  const h=p2[0]-p1[0],s=(t-p1[0])/h,m1=(p2[k]-p0[k])/(p2[0]-p0[0]),m2=(p3[k]-p1[k])/(p3[0]-p1[0]);
  return (2*s*s*s-3*s*s+1)*p1[k]+(s*s*s-2*s*s+s)*h*m1+(-2*s*s*s+3*s*s)*p2[k]+(s*s*s-s*s)*h*m2;
}
function surface(u,t){
  const width=interpolate(t,3),y=interpolate(t,1),z=interpolate(t,2),isBack=Math.max(0,(t-.5)*2);
  return [u*width,y+.008*u*u*(1-isBack)-.020*Math.abs(u)**4*Math.max(0,(t-.88)/.12),
    z-.047*Math.abs(u)**4*Math.max(0,1-t/.16)+.018*u*u*isBack];
}
const rows=80,cols=40,pos=[],norm=[],uv=[],ind=[];
function normal(u,t){
  const du=sub(surface(u+.0001,t),surface(u-.0001,t));
  const a=Math.max(0,t-.0001),b=Math.min(1,t+.0001),dt=sub(surface(u,b),surface(u,a));
  return unit(cross(du,dt));
}
for(const sign of [1,-1]){
  const first=pos.length;
  for(let j=0;j<=rows;j++)for(let i=0;i<=cols;i++){
    const u=i/cols*2-1,t=j/rows,n=normal(u,t),p=surface(u,t);
    pos.push(p.map((c,k)=>c+n[k]*.004*sign));norm.push(n.map(c=>c*sign));uv.push([u*.5+.5,t*1.8]);
  }
  for(let j=0;j<rows;j++)for(let i=0;i<cols;i++){
    const a=first+j*(cols+1)+i,b=a+1,c=a+cols+2,d=a+cols+1;
    ind.push(...(sign>0?[a,b,c,a,c,d]:[a,c,b,a,d,c]));
  }
}
meshes.push({name:'ContinuousBentOakSeatAndBack',pos,norm,uv,ind,material:0});
const perimeter=[];
for(let i=0;i<=cols;i++)perimeter.push([i/cols*2-1,0]);
for(let j=1;j<=rows;j++)perimeter.push([1,j/rows]);
for(let i=cols-1;i>=0;i--)perimeter.push([i/cols*2-1,1]);
for(let j=rows-1;j>0;j--)perimeter.push([-1,j/rows]);
const edge={name:'ExposedPlywoodEdge',pos:[],norm:[],uv:[],ind:[],material:1};
for(let i=0;i<perimeter.length;i++){
  const [u,t]=perimeter[i],[u2,t2]=perimeter[(i+1)%perimeter.length],p=surface(u,t),q=surface(u2,t2),n=normal(u,t),n2=normal(u2,t2),out=unit(cross(sub(q,p),n));
  const first=edge.pos.length;
  edge.pos.push(p.map((c,k)=>c+n[k]*.004),p.map((c,k)=>c-n[k]*.004),q.map((c,k)=>c-n2[k]*.004),q.map((c,k)=>c+n2[k]*.004));
  edge.norm.push(out,out,out,out);edge.uv.push([i*.04,0],[i*.04,1],[i*.04+.04,1],[i*.04+.04,0]);edge.ind.push(first,first+1,first+2,first,first+2,first+3);
}
meshes.push(edge);
function tube(name,points,radius=.0085,material=2,sides=12){
  const pos=[],norm=[],uv=[],ind=[];
  for(let i=0;i<points.length;i++){
    const t=unit(sub(points[Math.min(i+1,points.length-1)],points[Math.max(0,i-1)])),u=unit(cross(t,Math.abs(t[1])>.9?[1,0,0]:[0,1,0])),v=cross(t,u);
    for(let j=0;j<sides;j++){
      const a=j*Math.PI*2/sides,n=u.map((c,k)=>c*Math.cos(a)+v[k]*Math.sin(a));pos.push(points[i].map((c,k)=>c+radius*n[k]));norm.push(n);uv.push([i*.2,j/sides]);
      if(i<points.length-1){const a0=i*sides+j,b=i*sides+(j+1)%sides,c=(i+1)*sides+(j+1)%sides,d=(i+1)*sides+j;ind.push(a0,b,c,a0,c,d);}
    }
  }
  meshes.push({name,pos,norm,uv,ind,material});
}
for(const side of [-1,1]){
  const points=[];
  // Two quadratic bends connect the splayed feet to the under-seat side rail.
  function line(a,b,n){for(let i=0;i<n;i++){const t=i/n;points.push(a.map((v,k)=>v*(1-t)+b[k]*t));}}
  function bend(a,b,c,n){for(let i=0;i<n;i++){const t=i/n;points.push(a.map((v,k)=>(1-t)**2*v+2*(1-t)*t*b[k]+t*t*c[k]));}}
  const footFront=[side*.25,.008,.24],frontShoulder=[side*.211,.382,.184],frontTop=[side*.19,.419,.155];
  const rearTop=[side*.19,.419,-.152],rearShoulder=[side*.214,.382,-.19],footRear=[side*.25,.008,-.24];
  line(footFront,frontShoulder,10);bend(frontShoulder,[side*.207,.419,.18],frontTop,12);
  line(frontTop,rearTop,16);bend(rearTop,[side*.211,.419,-.18],rearShoulder,12);line(rearShoulder,footRear,10);points.push(footRear);
  tube(`BentSteelSideFrame_${side}`,points);
}
for(const z of [-.12,.12])tube(`UnderSeatCrossbar_${z}`,[[-.19,.407,z],[.19,.407,z]],.0085);
// Fit the assembled foot frame to 52 x 50 cm; leave the 45 cm shell independent.
const frame=meshes.filter(m=>m.material===2);let mx=0,mz=0,low=Infinity;
for(const m of frame)for(const p of m.pos){mx=Math.max(mx,Math.abs(p[0]));mz=Math.max(mz,Math.abs(p[2]));low=Math.min(low,p[1]);}
for(const m of frame){m.pos=m.pos.map(p=>[p[0]*.26/mx,p[1]-low,p[2]*.25/mz]);m.norm=m.norm.map(n=>unit([n[0]/(.26/mx),n[1],n[2]/(.25/mz)]));}
const shell=meshes.filter(m=>m.material!==2);let top=-Infinity;
for(const m of shell)for(const p of m.pos)top=Math.max(top,p[1]);
// Preserve the confirmed seat plane and set the back's upper center to 85 cm.
const yScale=(.85-.44)/(top-.44);
for(const m of shell){m.pos=m.pos.map(p=>[p[0],.44+(p[1]-.44)*yScale,p[2]]);m.norm=m.norm.map(n=>unit([n[0],n[1]/yScale,n[2]]));}
function wood(){
  const n=1024,c=Buffer.alloc(n*n*3),normal=Buffer.alloc(n*n*3);let seed=524485;
  const noise=()=>{seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;return(seed>>>0)/4294967296;};
  for(let y=0;y<n;y++)for(let x=0;x<n;x++){
    const u=x/n,v=y/n,grain=u*160+1.3*Math.sin(v*4+u*2)+.2*Math.sin(v*21);
    const broad=5*Math.sin(u*26+.3*Math.sin(v*5))+3*Math.sin(u*87+v*2),fine=2.2*Math.sin(grain*6.283)+1.3*Math.sin(grain*14);
    const k=(y*n+x)*3,value=broad+fine+(noise()-.5)*6;
    for(let j=0;j<3;j++)c[k+j]=Math.max(0,Math.min(255,def.finish.wood_srgb[j]+value));
    normal[k]=128+4*Math.cos(grain*6.283);normal[k+1]=128;normal[k+2]=255;
  }
  return [png(n,n,c),png(n,n,normal)];
}
const materials=[{name:'Continuous oak veneer grain',pbrMetallicRoughness:{baseColorTexture:{index:0},roughnessFactor:.62,metallicFactor:0},normalTexture:{index:1,scale:.18}},
 {name:'Plywood edge',pbrMetallicRoughness:{baseColorFactor:[.24,.14,.065,1],metallicFactor:0,roughnessFactor:.7}},
 {name:'Black powder-coated tubular steel',pbrMetallicRoughness:{baseColorFactor:[.014,.016,.015,1],metallicFactor:.5,roughnessFactor:.38}}];
const bytes=encodeGlb(def,meshes,materials,wood()),dest=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.readFileSync(dest).equals(bytes))throw Error('Outdated shell chair');}else{fs.mkdirSync(path.dirname(dest),{recursive:true});fs.writeFileSync(dest,bytes);}
console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes)`);
