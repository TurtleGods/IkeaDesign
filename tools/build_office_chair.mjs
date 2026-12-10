// Golden-brown leather-look office chair at its maximum 56 cm seat height.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
import {pillow,tubeMesh} from './upholstered_parts.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/office-chair-cognac-64.json'),'utf8'));
const check=process.argv.includes('--check'),meshes=[];
const pad=(...args)=>{const p=pillow(...args);meshes.push(p.mesh);return p;};
const tube=(name,points,r=.009,mat=1)=>meshes.push(tubeMesh(name,points,r,mat,false));
const radians=d=>d*Math.PI/180;
const seat=pad('TuftedLeatherSeat',[.51,.115,.42],[0,.5025,0],5,0,'seat',0,36);
const back=pad('TwoButtonLeatherBack',[.46,.34,.09],[0,.774,-.235],4.5,-radians(14),'office',0,36);
let high=-Infinity;for(const p of back.mesh.pos)high=Math.max(high,p[1]);for(const p of back.mesh.pos)p[1]+=.95-high;
for(const x of [-.09,.09])pad('CoveredBackButton_'+x,[.015,.015,.006],[x,.774+.95-high,-.235+.045-.020],2.5,-radians(14),'',0,8);
function welt(name,point,axis,slice,power=5){
  const points=[],r=(1-Math.abs(slice)**power)**(1/power);
  for(let i=0;i<160;i++){const a=i*Math.PI*2/160,q=[0,0,0];q[axis]=slice;q[(axis+1)%3]=r*Math.sign(Math.cos(a))*Math.abs(Math.cos(a))**(2/power);q[(axis+2)%3]=r*Math.sign(Math.sin(a))*Math.abs(Math.sin(a))**(2/power);points.push(point(q));}
  meshes.push(tubeMesh(name,points,.0017,0,true));
}
welt('SeatPerimeterPiping',seat.point,1,-.35);
welt('BackPerimeterPiping',q=>{const p=back.point(q);p[1]+=.95-high;return p;},2,-.30,4.5);
for(const s of [-1,1]){
  const arm=pad('LeatherArmPad_'+s,[.09,.045,.23],[s*.27,.7275,.02],4,0,'',0,16);
  welt('ArmPadSeam_'+s,arm.point,1,-.30,4);
  tube('CurvedSteelArm_'+s,[[s*.27,.706,.11],[s*.285,.67,.12],[s*.295,.53,.13],[s*.285,.48,.115],[s*.245,.475,-.16]],.009,1);
  tube('BackSupport_'+s,[[s*.10,.44,-.16],[s*.10,.69,-.235]],.009,1);
}
pad('UnderseatTiltMechanism',[.25,.06,.22],[0,.413,0],5,0,'',1,12);
tube('LiftCylinder',[[0,.13,0],[0,.38,0]],.026,1);
tube('Piston',[[0,.32,0],[0,.44,0]],.013,2);
tube('AdjustmentLever',[[.10,.416,0],[.20,.405,.02]],.007,1);
pad('AdjustmentLeverGrip',[.075,.019,.024],[.215,.405,.02],4,0,'',1,8);
for(let i=0;i<5;i++){
  const a=radians(-90+i*72),ca=Math.cos(a),sa=Math.sin(a);
  const spoke=pad('FiveStarSpoke_'+i,[.27,.035,.045],[0,0,0],6,0,'',1,10).mesh;
  for(const p of spoke.pos){const r=p[0]+.145,z=p[2];p[0]=r*ca-z*sa;p[2]=r*sa+z*ca;p[1]+=.135-r*.10;}
  for(const n of spoke.norm){const x=n[0],z=n[2];n[0]=x*ca-z*sa;n[2]=x*sa+z*ca;}
  const cx=.276*ca,cz=.276*sa;
  tube('CasterFork_'+i,[[cx,.075,cz],[cx,.115,cz]],.012,1);
  pad('CasterYoke_'+i,[.055,.03,.05],[cx,.064,cz],4,0,'',1,8);
  // Paired rounded caster wheels and a black swivel housing.
  for(const side of [-1,1]){
    const wheel=pad(`CasterWheel_${i}_${side}`,[.017,.064,.064],[0,0,0],2.5,0,'',1,12).mesh;
    for(const p of wheel.pos){const x=p[0]+side*.012,z=p[2];p[0]=cx+x*ca-z*sa;p[2]=cz+x*sa+z*ca;p[1]+=.032;}
    for(const n of wheel.norm){const x=n[0],z=n[2];n[0]=x*ca-z*sa;n[2]=x*sa+z*ca;}
  }
}
const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
const scales=def.dimensions_m.map((v,i)=>v/(hi[i]-lo[i]));
for(const m of meshes){m.pos=m.pos.map(p=>p.map((v,i)=>(v-(i===1?lo[i]:(hi[i]+lo[i])/2))*scales[i]));m.norm=m.norm.map(n=>{const v=n.map((c,i)=>c/scales[i]),l=Math.hypot(...v);return v.map(c=>c/l);});}
const n=512,c=Buffer.alloc(n*n*3),normal=Buffer.alloc(n*n*3);let seed=645195;
for(let y=0;y<n;y++)for(let x=0;x<n;x++){seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;const noise=((seed>>>0)/4294967296-.5)*6,k=(y*n+x)*3;for(let j=0;j<3;j++)c[k+j]=[183,117,72][j]+noise;normal[k]=128+noise;normal[k+1]=128-noise;normal[k+2]=255;}
const materials=[{name:'Golden brown leather',pbrMetallicRoughness:{baseColorTexture:{index:0},baseColorFactor:[.75,.75,.75,1],metallicFactor:0,roughnessFactor:.55},normalTexture:{index:1,scale:.22}},
 {name:'Black office chair frame',pbrMetallicRoughness:{baseColorFactor:[.015,.017,.015,1],metallicFactor:.45,roughnessFactor:.38}},
 {name:'Lift piston metal',pbrMetallicRoughness:{baseColorFactor:[.28,.29,.30,1],metallicFactor:.9,roughnessFactor:.22}}];
const bytes=encodeGlb(def,meshes,materials,[png(n,n,c),png(n,n,normal)]),dest=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.readFileSync(dest).equals(bytes))throw Error('Outdated office chair');}else fs.writeFileSync(dest,bytes);
console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes)`);
