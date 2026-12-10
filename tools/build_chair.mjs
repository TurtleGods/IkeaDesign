// Orange corduroy lounge chair. No third-party modules or modeling applications.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/chair-orange-63.json'),'utf8'));
const check=process.argv.includes('--check');
const sub=(a,b)=>a.map((v,i)=>v-b[i]);
const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
const rotate=(v,a)=>[v[0],v[1]*Math.cos(a)-v[2]*Math.sin(a),v[1]*Math.sin(a)+v[2]*Math.cos(a)];
const meshes=[];
const radians=d=>d*Math.PI/180;
function bounds(ms){const lo=[Infinity,Infinity,Infinity],hi=lo.map(x=>-x);for(const m of ms)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}return {lo,hi,size:hi.map((v,i)=>v-lo[i])};}
function pillow(name,size,center,power=6,angle=0,tuft='',material=0,steps=32) {
  const pos=[],norm=[],uv=[],ind=[];
  function point(q) {
    const f=q.reduce((s,c)=>s+Math.abs(c)**power,0)**(-1/power);
    const a=q.map(c=>c*f),v=a.map((c,i)=>c*size[i]/2);
    if(tuft) {
      const [u,w]=tuft==='seat'?[0,2]:[0,1],surface=tuft==='seat'?1:2;
      const buttons=tuft==='seat'?[.125,.10]:[.082,.070];
      let dent=0;
      for(const x of [-buttons[0],buttons[0]])for(const y of [-buttons[1],buttons[1]]){
        const dx=v[u]-x,dy=v[w]-y;
        dent+=.022*Math.exp(-(dx*dx+dy*dy)/.0011);
        dent+=.0035*Math.exp(-dx*dx/.000055)*Math.exp(-dy*dy/.012);
        dent+=.0025*Math.exp(-dy*dy/.000055)*Math.exp(-dx*dx/.015);
      }
      v[surface]-=dent*Math.max(0,a[surface])**3;
    }
    return rotate(v,angle).map((c,i)=>c+center[i]);
  }
  for(let axis=0;axis<3;axis++)for(const sign of [-1,1]){
    const u=(axis+1)%3,v=(axis+2)%3,first=pos.length;
    const at=(s,t)=>{const q=[0,0,0];q[axis]=sign;q[u]=s;q[v]=t;return point(q);};
    for(let j=0;j<=steps;j++)for(let i=0;i<=steps;i++){
      const s=i/steps*2-1,t=j/steps*2-1;
      pos.push(at(s,t));norm.push(unit(cross(sub(at(s+.0001,t),at(s-.0001,t)),sub(at(s,t+.0001),at(s,t-.0001)))).map(c=>c*sign));
      // On the back the warp is vertical; on the seat it follows the front-to-back direction.
      uv.push([s*size[u]/(2*def.fabric.tile_m),t*size[v]/(2*def.fabric.tile_m)]);
    }
    for(let j=0;j<steps;j++)for(let i=0;i<steps;i++){
      const a=first+j*(steps+1)+i,b=a+1,c=a+steps+2,d=a+steps+1;
      ind.push(...(sign>0?[a,b,c,a,c,d]:[a,c,b,a,d,c]));
    }
  }
  const mesh={name,pos,norm,uv,ind,material};meshes.push(mesh);return {mesh,point};
}
function tube(name,points,radius=.0018,material=1,closed=true){
  const pos=[],norm=[],uv=[],ind=[],sides=8,n=points.length;
  for(let i=0;i<n;i++){
    const before=points[closed?(i+n-1)%n:Math.max(0,i-1)],after=points[closed?(i+1)%n:Math.min(n-1,i+1)];
    const t=unit(sub(after,before)),u=unit(cross(t,Math.abs(t[1])>.95?[1,0,0]:[0,1,0])),v=cross(t,u);
    for(let j=0;j<sides;j++){
      const a=j*2*Math.PI/sides,normal=u.map((c,k)=>c*Math.cos(a)+v[k]*Math.sin(a));
      pos.push(points[i].map((c,k)=>c+radius*normal[k]));norm.push(normal);uv.push([i*.05,j/sides]);
      if(closed||i<n-1){const a=i*sides+j,b=i*sides+(j+1)%sides,c=((i+1)%n)*sides+(j+1)%sides,d=((i+1)%n)*sides+j;ind.push(a,b,c,a,c,d);}
    }
  }
  meshes.push({name,pos,norm,uv,ind,material});
}
function welt(name,point,axis,slice){
  const p=6,r=(1-Math.abs(slice)**p)**(1/p),pts=[];
  for(let i=0;i<192;i++){
    const a=i*Math.PI*2/192,q=[0,0,0];q[axis]=slice;
    q[(axis+1)%3]=r*Math.sign(Math.cos(a))*Math.abs(Math.cos(a))**(2/p);
    q[(axis+2)%3]=r*Math.sign(Math.sin(a))*Math.abs(Math.sin(a))**(2/p);
    pts.push(point(q));
  }
  tube(name,pts);
}
const seatAngle=-radians(def.construction.seat_tilt_degrees);
const seat=pillow('TuftedSeatCushion',[.628,.105,.475],[0,.346,.135],6,seatAngle,'seat',0,48);
// Calibrate the cushion itself to the supplied 63 x 47 cm seating footprint and 43 cm front seat height.
const sb=bounds([seat.mesh]);
const seatTransform=p=>[p[0]*(.626/sb.size[0]),p[1]+.43-sb.hi[1],(p[2]-sb.hi[2])*(.47/sb.size[2])+.375];
seat.mesh.pos=seat.mesh.pos.map(seatTransform);
const seatPoint=q=>seatTransform(seat.point(q));
welt('SeatCushionPerimeterWelt',seatPoint,1,-.40);
const pan=pillow('UpholsteredTiltedSeatPan',[.607,.077,.455],[0,.279,.105],6,seatAngle);
welt('SeatPanSeam',pan.point,1,-.36);
const back=pillow('ReclinedTuftedBack',[.612,.374,.20],[0,.485,-.222],6,-radians(18),'back',0,48);
const bb=bounds([back.mesh]);
const backTransform=p=>[p[0],p[1]+.678-bb.hi[1],p[2]-.375-bb.lo[2]];
back.mesh.pos=back.mesh.pos.map(backTransform);
const backPoint=q=>backTransform(back.point(q));
welt('BackPanelPerimeterWelt',backPoint,2,-.40);
pillow('ContinuousRearUpholsteredShell',[.595,.12,.14],[0,.275,-.102],6,-radians(18));
// Four covered buttons nestled inside actual sculpted recesses in the back.
for(const x of [-.082,.082])for(const y of [-.070,.070]){
  const p=backTransform(rotate([x,y,.1-.021],-radians(18)).map((v,i)=>v+[0,.485,-.222][i]));
  pillow(`CoveredBackButton_${x}_${y}`,[.015,.015,.006],p,2.5,-radians(18),'',1,8);
}
// Profile of the central chromed swivel pedestal. Five radial cast-metal spokes.
function lathe(name,profile,material){
  const pos=[],norm=[],uv=[],ind=[],segments=48;
  for(let j=0;j<profile.length;j++)for(let i=0;i<=segments;i++){
    const a=i*Math.PI*2/segments,[r,y]=profile[j],p0=profile[Math.max(0,j-1)],p1=profile[Math.min(profile.length-1,j+1)];
    const n=unit([p1[1]-p0[1],p0[0]-p1[0],0]);
    pos.push([r*Math.cos(a),y,r*Math.sin(a)]);norm.push([n[0]*Math.cos(a),n[1],n[0]*Math.sin(a)]);uv.push([i/segments,j/(profile.length-1)]);
    if(j<profile.length-1&&i<segments){const b=j*(segments+1)+i,c=b+segments+1;ind.push(b,c,b+1,b+1,c,c+1);}
  }
  meshes.push({name,pos,norm,uv,ind,material});
}
lathe('ChromeSwivelHub',[[.001,.013],[.029,.013],[.034,.025],[.035,.078],[.025,.09],[.022,.102],[.001,.102]],2);
lathe('BlackPivotCollar',[[.001,.098],[.024,.098],[.024,.117],[.001,.117]],3);
lathe('OrangeUnderseatSocket',[[.001,.11],[.027,.11],[.06,.145],[.13,.205],[.001,.205]],0);
for(let i=0;i<5;i++){
  const a=radians(-90+i*72),spoke=pillow(`ChromeStarSpoke_${i+1}`,[.296,.022,.043],[0,0,0],5,0,'',2,12);
  for(const p of spoke.mesh.pos){const r=p[0]+.165,z=p[2];p[0]=r*Math.cos(a)-z*Math.sin(a);p[1]+=.077-(r/.313)*.062;p[2]=r*Math.sin(a)+z*Math.cos(a);}
  for(const n of spoke.mesh.norm){const x=n[0],z=n[2];n[0]=x*Math.cos(a)-z*Math.sin(a);n[2]=x*Math.sin(a)+z*Math.cos(a);}
  pillow(`RecessedFootGlide_${i+1}`,[.023,.008,.023],[.299*Math.cos(a),.004,.299*Math.sin(a)],5,0,'',3,6);
}
// Exact overall bounding box; include piping and feet, keeping a floor-centered origin.
const box=bounds(meshes),scale=def.dimensions_m.map((v,i)=>v/box.size[i]);
for(const m of meshes){
  m.pos=m.pos.map(p=>p.map((v,i)=>(v-(i===1?box.lo[i]:(box.hi[i]+box.lo[i])/2))*scale[i]));
  m.norm=m.norm.map(n=>unit(n.map((v,i)=>v/scale[i])));
  if(m.pos.flat().some(v=>!Number.isFinite(v))||m.ind.some(i=>i<0||i>=m.pos.length))throw Error(`Invalid mesh: ${m.name}`);
}
function textures(){
  const n=512,color=Buffer.alloc(n*n*3),normal=Buffer.alloc(n*n*3);let seed=6307543;
  const noise=()=>{seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;return (seed>>>0)/4294967296;};
  for(let y=0;y<n;y++)for(let x=0;x<n;x++){
    const k=(y*n+x)*3,rib=Math.cos(x*Math.PI/4),grain=(noise()-.5)*10;
    for(let c=0;c<3;c++)color[k+c]=Math.max(0,Math.min(255,def.fabric.color_srgb[c]+rib*7+grain));
    normal[k]=128+22*Math.sin(x*Math.PI/4);normal[k+1]=128+(noise()-.5)*3;normal[k+2]=253;
  }
  return [png(n,n,color),png(n,n,normal)];
}
const materials=[
  {name:'Orange corduroy',pbrMetallicRoughness:{baseColorTexture:{index:0},metallicFactor:0,roughnessFactor:.88},normalTexture:{index:1,scale:.55}},
  {name:'Orange covered buttons and welts',pbrMetallicRoughness:{baseColorTexture:{index:0},baseColorFactor:[.90,.90,.90,1],metallicFactor:0,roughnessFactor:.92}},
  {name:'Polished chrome star base',pbrMetallicRoughness:{baseColorFactor:[.72,.75,.78,1],metallicFactor:.95,roughnessFactor:.17}},
  {name:'Black pedestal collar and glides',pbrMetallicRoughness:{baseColorFactor:[.009,.009,.01,1],metallicFactor:.15,roughnessFactor:.55}}
];
const glb=encodeGlb(def,meshes,materials,textures());
const relative=`models/${def.id}.glb`,dest=path.join(pack,relative);
if(check){if(!fs.readFileSync(dest).equals(glb))throw Error('Outdated chair GLB');}
else {fs.mkdirSync(path.dirname(dest),{recursive:true});fs.writeFileSync(dest,glb);}
console.log(`${check?'Verified':'Built'} ${relative} (${glb.length} bytes, ${meshes.reduce((s,m)=>s+m.ind.length/3,0)} triangles)`);
