// Five storage/workspace pieces and a small rug; all data embedded in GLB.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
import {boxMesh} from './solid_parts.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const check=process.argv.includes('--check');let meshes=[];
const box=(...args)=>meshes.push(boxMesh(...args));
const sub=(a,b)=>a.map((v,i)=>v-b[i]),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
function tube(name,a,b,r=.008,material=1,segments=24){
  const t=unit(sub(b,a)),u=unit(cross(t,Math.abs(t[1])>.9?[1,0,0]:[0,1,0])),v=cross(t,u),pos=[],norm=[],uv=[],ind=[];
  for(const p of [a,b])for(let j=0;j<segments;j++){const angle=j*Math.PI*2/segments,n=u.map((c,k)=>c*Math.cos(angle)+v[k]*Math.sin(angle));pos.push(p.map((c,k)=>c+r*n[k]));norm.push(n);uv.push([j/segments,0]);}
  for(let j=0;j<segments;j++){const k=(j+1)%segments;ind.push(j,k,k+segments,j,k+segments,j+segments);}
  for(const [p,sign,offset]of [[a,-1,0],[b,1,segments]]){const center=pos.length;pos.push(p);norm.push(t.map(c=>c*sign));uv.push([.5,.5]);for(let j=0;j<segments;j++){const k=(j+1)%segments;ind.push(...(sign>0?[center,offset+j,offset+k]:[center,offset+k,offset+j]));}}
  meshes.push({name,pos,norm,uv,ind,material});
}
// An extruded board with a genuine circular through-hole. plane=xy for drawer pulls, xz for cable ports.
function holeBoard(name,width,height,center,thickness,radius,hole=[0,0],plane='xy',material=0){
  const angles=Array.from({length:64},(_,i)=>i*Math.PI*2/64);
  for(const x of [-width/2,width/2])for(const y of [-height/2,height/2])angles.push((Math.atan2(y-hole[1],x-hole[0])+Math.PI*2)%(Math.PI*2));
  angles.sort((a,b)=>a-b);const pos=[],norm=[],uv=[],ind=[];
  const world=(x,y,d)=>plane==='xy'?[center[0]+x,center[1]+y,center[2]+d]:[center[0]+x,center[1]+d,center[2]+y];
  const faceN=plane==='xy'?[0,0,1]:[0,1,0],winding=plane==='xy'?1:-1;
  function quad(points,n,reverse=false){const k=pos.length;pos.push(...points);norm.push(n,n,n,n);uv.push([0,0],[1,0],[1,1],[0,1]);ind.push(...(reverse?[k,k+2,k+1,k,k+3,k+2]:[k,k+1,k+2,k,k+2,k+3]));}
  const ring=angles.map(a=>{const c=Math.cos(a),s=Math.sin(a),tx=Math.abs(c)<1e-10?Infinity:((c>0?width/2:-width/2)-hole[0])/c,ty=Math.abs(s)<1e-10?Infinity:((s>0?height/2:-height/2)-hole[1])/s,d=Math.min(tx,ty);return {inner:[hole[0]+radius*c,hole[1]+radius*s],outer:[hole[0]+d*c,hole[1]+d*s]};});
  for(let j=0;j<ring.length;j++){
    const a=ring[j],b=ring[(j+1)%ring.length];
    if(Math.hypot(a.inner[0]-b.inner[0],a.inner[1]-b.inner[1])<1e-8)continue;
    for(const sign of [1,-1])quad([world(...a.inner,sign*thickness/2),world(...a.outer,sign*thickness/2),world(...b.outer,sign*thickness/2),world(...b.inner,sign*thickness/2)],faceN.map(v=>v*sign),sign*winding<0);
    const mid=angles[j],inN=plane==='xy'?[-Math.cos(mid),-Math.sin(mid),0]:[-Math.cos(mid),0,-Math.sin(mid)];
    quad([world(...a.inner,-thickness/2),world(...a.inner,thickness/2),world(...b.inner,thickness/2),world(...b.inner,-thickness/2)],inN,winding<0);
  }
  meshes.push({name,pos,norm,uv,ind,material});
  // Outside vertical edges are visible only at the board perimeter; thin strips close them.
  if(plane==='xy'){for(const x of [-width/2,width/2])box(name+'_Side_'+x,[.001,height,thickness],[center[0]+x,center[1],center[2]],material);}
}
function sideProfile(name,x){
  const polygon=[[-.20,.78],[.20,.78],[.20,.13],[-.02,0],[-.18,0],[-.18,.02],[-.20,.02]],pos=[],norm=[],uv=[],ind=[];
  // This profile is star-shaped from the top rear corner, including the baseboard notch.
  for(const sign of [-1,1]){const first=pos.length;for(const [z,y]of polygon){pos.push([x+sign*.005,y,z]);norm.push([sign,0,0]);uv.push([z,y]);}for(let i=1;i<polygon.length-1;i++)ind.push(...(sign>0?[first,first+i,first+i+1]:[first,first+i+1,first+i]));}
  for(let i=0;i<polygon.length;i++){const a=polygon[i],b=polygon[(i+1)%polygon.length],first=pos.length,n=unit([0,b[0]-a[0],a[1]-b[1]]);pos.push([x-.005,a[1],a[0]],[x+.005,a[1],a[0]],[x+.005,b[1],b[0]],[x-.005,b[1],b[0]]);norm.push(n,n,n,n);uv.push([0,0],[1,0],[1,1],[0,1]);ind.push(first,first+1,first+2,first,first+2,first+3);}
  meshes.push({name,pos,norm,uv,ind,material:0});
}
function drawers(){
  sideProfile('ShapedSideLeft',-.34);sideProfile('ShapedSideRight',.34);
  box('RearPanel',[.67,.62,.01],[0,.44,-.195]);box('BottomFrame',[.67,.012,.38],[0,.136,0]);
  box('RecessedTrayTop',[.67,.012,.38],[0,.760,0]);box('RaisedRearLip',[.67,.014,.01],[0,.773,-.195]);
  box('HiddenWallCleat',[.60,.025,.012],[0,.724,-.182],1);
  const h=.2013333333;
  for(let i=0;i<3;i++){
    const y=.145+h/2+i*(h+.003),prefix=`Drawer${i+1}`;
    holeBoard(prefix+'_Front',.664,h,[0,y,.193],.014,.008);
    tube(prefix+'_Recess',[0,y,.191],[0,y,.193],.0078,1,32);
    box(prefix+'_Bottom',[.65,.008,.34],[0,y-.070,.016]);
    for(const side of [-1,1])box(prefix+'_InnerSide_'+side,[.01,.11,.33],[side*.32,y-.011,.021]);
    box(prefix+'_InnerBack',[.65,.11,.01],[0,y-.011,-.149]);
  }
}
function doors(){
  box('Top',[.70,.018,.35],[0,.691,0]);box('Bottom',[.70,.018,.35],[0,.009,0]);
  for(const s of [-1,1])box('Side'+s,[.018,.664,.35],[s*.341,.35,0]);
  box('Back',[.664,.664,.008],[0,.35,-.171]);box('InteriorShelf',[.664,.018,.315],[0,.35,-.004]);
  for(const s of [-1,1])box('FlushDoor'+s,[.329,.659,.016],[s*.1665,.35,.165]);
}
function blackShelf(){
  for(const x of [-.3025,.3025])for(const z of [-.1425,.1625])tube('RoundPost_'+x+'_'+z,[x,0,z],[x,1.41,z],.0125,1);
  for(const y of [.07,.39,.71,1.36]){
    box('Shelf_'+y,[.56,.008,.29],[0,y,.01],1);
    box('ShelfFrontFold_'+y,[.56,.014,.008],[0,y-.008,.151],1);
    for(const x of [-.291,.291])box('ShelfMount_'+x+'_'+y,[.026,.016,.29],[x,y-.005,.01],1);
  }
  tube('RearBraceA',[-.29,.40,-.149],[.29,1.03,-.149],.0027,1,12);
  tube('RearBraceB',[.29,.40,-.149],[-.29,1.03,-.149],.0027,1,12);
  for(const y of [.40,1.32])tube('WallBracket_'+y,[.3025,y,-.1425],[.3025,y,-.175],.005,1,12);
}
function drawerBox(name,x){
  box(name+'_Front',[.669,.082,.016],[x,.676,.242]);
  box(name+'_Bottom',[.64,.008,.38],[x,.639,.027]);
  for(const side of [-1,1])box(name+'_Side'+side,[.01,.06,.36],[x+side*.315,.673,.037]);
  box(name+'_Back',[.64,.06,.01],[x,.673,-.148]);
}
function desk(){
  holeBoard('DeskTopWithCablePort',1.42,.50,[0,.7375,0],.025,.020,[.60,-.17],'xz');
  for(const z of [-.2495,.2495])box('TopFrontBackEdge_'+z,[1.42,.025,.001],[0,.7375,z]);
  for(const x of [-.7095,.7095])box('TopSideEdge_'+x,[.001,.025,.50],[x,.7375,0]);
  tube('CableGrommet',[.60,.748,-.17],[.60,.750,-.17],.023,3,40);
  tube('CablePortDarkInterior',[.60,.715,-.17],[.60,.719,-.17],.018,1,32);
  box('LeftPanel',[.025,.725,.50],[-.6975,.3625,0]);
  for(const z of [-.2375,.2375])box('RightLoopUpright'+z,[.025,.725,.025],[.6975,.3625,z]);
  box('RightLoopBottom',[.025,.025,.50],[.6975,.0125,0]);box('RightApron',[.025,.10,.50],[.6975,.675,0]);
  box('DrawerDivider',[.014,.095,.41],[0,.6775,.035]);box('RearApron',[1.37,.095,.014],[0,.6775,-.243]);
  drawerBox('LeftDrawer',-.3435);drawerBox('RightDrawer',.3435);
}
function wallShelf(){
  box('OakShelfBoard',[1.01,.020,.20],[0,.20,0],2);
  box('BlackUnderShelfRail',[1.01,.008,.022],[0,.186,.087],1);
  for(const x of [-.47,.47]){
    box('WallBracketVertical_'+x,[.018,.19,.018],[x,.095,-.091],1);
    box('WallBracketArm_'+x,[.018,.016,.19],[x,.182,.004],1);
    tube('BracketBolt_'+x,[x,.178,.088],[x,.178,.096],.004,1,12);
  }
}
function woodTexture(){const n=512,c=Buffer.alloc(n*n*3),normal=Buffer.alloc(n*n*3);for(let y=0;y<n;y++)for(let x=0;x<n;x++){const k=(y*n+x)*3,g=5*Math.sin(y*.085+Math.sin(x*.008)) + 2*Math.sin(y*.87+Math.sin(x*.02));for(let j=0;j<3;j++)c[k+j]=[157,128,99][j]+g;normal[k]=128;normal[k+1]=128+3*Math.cos(y*.87);normal[k+2]=255;}return[png(n,n,c),png(n,n,normal)];}
function smallRug(){
  box('BoundShortPileRug',[.90,.0078,.60],[0,.0039,0],4);
  const w=1024,h=684,c=Buffer.alloc(w*h*3),n=Buffer.alloc(w*h*3);let seed=6090;
  for(let y=0;y<h;y++)for(let x=0;x<w;x++){
    seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;const noise=((seed>>>0)/4294967296-.5)*10;
    const u=x/(w-1),v=y/(h-1),edge=u<.012||u>.988||v<.016||v>.984;
    let rgb;
    if(edge)rgb=[19,25,24];else if(v<.52)rgb=Math.floor((u-.012)*25)%2===0?[8,87,124]:[217,211,192];
    else rgb=Math.floor((v-.52)*16)%2===0?[217,211,192]:[18,25,23];
    const k=(y*w+x)*3;for(let j=0;j<3;j++)c[k+j]=Math.max(0,Math.min(255,rgb[j]+noise));n[k]=128+noise*.4;n[k+1]=128+noise*.5;n[k+2]=255;
  }
  // Top only: a correctly oriented full-image UV mapping, with a shallow pile variation.
  const pos=[[-.45,.0079,-.30],[-.45,.008,.30],[.45,.008,.30],[.45,.008,-.30]],norm=pos.map(()=>[0,1,0]),uv=[[0,0],[0,1],[1,1],[1,0]];
  meshes.push({name:'BlueBlackStripedPile',pos,norm,uv,ind:[0,1,2,0,2,3],material:2});return[png(w,h,c),png(w,h,n)];
}
const sources=['drawer-white-69.json','storage-white-70.json','shelf-black-63.json','desk-white-142.json','wall-shelf-oak-101.json','rug-blue-black-60x90.json'];
for(const source of sources){
  const def=JSON.parse(fs.readFileSync(path.join(pack,'source',source),'utf8'));meshes=[];
  const kind=def.construction.kind;
  let textures=woodTexture();
  if(kind==='drawers')drawers();if(kind==='doors')doors();if(kind==='open-shelf')blackShelf();if(kind==='desk')desk();if(kind==='wall-shelf')wallShelf();if(kind==='small-rug')textures=smallRug();
  const materials=[{name:'Warm white painted board',pbrMetallicRoughness:{baseColorFactor:[.84,.85,.81,1],metallicFactor:0,roughnessFactor:.72}},
    {name:'Dark hardware and frame',pbrMetallicRoughness:{baseColorFactor:[.012,.015,.014,1],metallicFactor:.45,roughnessFactor:.40}},
    {name:kind==='small-rug'?'Blue black striped short pile':'Natural wood shelf',pbrMetallicRoughness:{baseColorTexture:{index:0},metallicFactor:0,roughnessFactor:kind==='small-rug'?1:.67},normalTexture:{index:1,scale:.25}},
    {name:'Pale cable port trim',pbrMetallicRoughness:{baseColorFactor:[.54,.55,.52,1],roughnessFactor:.7,metallicFactor:0}},
    {name:'Black rug edge binding',pbrMetallicRoughness:{baseColorFactor:[.008,.012,.01,1],roughnessFactor:1,metallicFactor:0}}];
  const bytes=encodeGlb(def,meshes,materials,textures),dest=path.join(pack,`models/${def.id}.glb`);
  if(check){if(!fs.readFileSync(dest).equals(bytes))throw Error(`Outdated ${def.id}`);}else fs.writeFileSync(dest,bytes);
  console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes)`);
}
