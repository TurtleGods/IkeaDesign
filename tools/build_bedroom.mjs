// Master bedroom set: storage bed with bedding, the lit wall panel behind it, and a full-wall wardrobe.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
import {boxMesh} from './solid_parts.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const check=process.argv.includes('--check');
const pow=(v,e)=>Math.sign(v)*Math.abs(v)**e;
// A cushion: a squared-off ellipsoid, leaned about the X axis (negative leans its top toward the headboard).
function cushion(name,half,center,lean,material,square=.42){
  const pos=[],norm=[],uv=[],ind=[],rows=16,columns=32,c=Math.cos(lean*Math.PI/180),s=Math.sin(lean*Math.PI/180);
  const turn=([x,y,z])=>[x,y*c-z*s,y*s+z*c];
  for(let j=0;j<=rows;j++)for(let i=0;i<=columns;i++){
    const lat=-Math.PI/2+Math.PI*j/rows,lon=Math.PI*2*i/columns;
    const p=[pow(Math.cos(lat),square)*pow(Math.cos(lon),square),pow(Math.sin(lat),square),pow(Math.cos(lat),square)*pow(Math.sin(lon),square)];
    const n=p.map((v,k)=>pow(v,2/square-1)/half[k]),l=Math.hypot(...n)||1;
    pos.push(turn(p.map((v,k)=>v*half[k])).map((v,k)=>v+center[k]));norm.push(turn(n.map(v=>v/l)));uv.push([i/columns,j/rows]);
    if(j<rows&&i<columns){const b=j*(columns+1)+i,d=b+columns+1;ind.push(b,d,b+1,b+1,d,d+1);}
  }
  return {name,pos,norm,uv,ind,material};
}
// glTF colour factors are linear.
const palette={
  oak:{name:'Light oak veneer',pbrMetallicRoughness:{baseColorFactor:[.74,.56,.36,1],metallicFactor:0,roughnessFactor:.6}},
  gap:{name:'Drawer shadow gap',pbrMetallicRoughness:{baseColorFactor:[.22,.15,.09,1],metallicFactor:0,roughnessFactor:.9}},
  sheet:{name:'White cotton',pbrMetallicRoughness:{baseColorFactor:[.90,.90,.88,1],metallicFactor:0,roughnessFactor:.95}},
  duvet:{name:'Beige linen',pbrMetallicRoughness:{baseColorFactor:[.60,.54,.44,1],metallicFactor:0,roughnessFactor:.95}},
  olive:{name:'Olive linen',pbrMetallicRoughness:{baseColorFactor:[.20,.17,.10,1],metallicFactor:0,roughnessFactor:.95}},
  tan:{name:'Tan linen',pbrMetallicRoughness:{baseColorFactor:[.50,.37,.22,1],metallicFactor:0,roughnessFactor:.95}},
  door:{name:'Off-white laminate',pbrMetallicRoughness:{baseColorFactor:[.80,.77,.71,1],metallicFactor:0,roughnessFactor:.7}},
  fabric:{name:'Greige fabric panel',pbrMetallicRoughness:{baseColorFactor:[.56,.51,.44,1],metallicFactor:0,roughnessFactor:.95}},
  rail:{name:'Dark hanging rail',pbrMetallicRoughness:{baseColorFactor:[.05,.05,.05,1],metallicFactor:.2,roughnessFactor:.5}},
  grey:{name:'Grey cloth',pbrMetallicRoughness:{baseColorFactor:[.27,.27,.25,1],metallicFactor:0,roughnessFactor:.95}},
  bulb:{name:'Warm light strip',pbrMetallicRoughness:{baseColorFactor:[1,.80,.48,1],metallicFactor:0,roughnessFactor:.4}}
};
const names=Object.keys(palette),box=(name,size,center,material)=>boxMesh(name,size,center,names.indexOf(material));
const pillow=(name,half,center,lean,material)=>cushion(name,half,center,lean,names.indexOf(material));
const builders={
  // +Z is the foot of the bed; the head end sits flush at -Z.
  'platform-bed-oak-152'(def){
    const [w,h,l]=def.frame_m,[mw,mh,ml]=def.mattress_m,top=h+mh,parts=[
      box('OakStorageBase',[w,h-.02,l],[0,(h-.02)/2,0],'oak'),
      box('OakPlatformEdge',[w,.02,l],[0,h-.01,0],'oak'),
      box('WhiteMattress',[mw,mh,ml],[0,h+mh/2,0],'sheet'),
      box('BeigeDuvet',[mw+.08,.05,1.25],[0,top+.025,l/2-.62],'duvet'),
      box('BeigeDuvetFoot',[mw+.08,.26,.03],[0,top-.08,l/2+.015],'duvet'),
      box('OliveThrow',[mw+.10,.02,.30],[0,top+.06,-.20],'olive'),
      box('WhiteSheetFold',[mw,.03,.14],[0,top+.015,-.37],'sheet')
    ];
    for(const side of [-1,1]){
      const tag=side<0?'Left':'Right';
      parts.push(box(`BeigeDuvetDrape${tag}`,[.03,.24,1.25],[side*(mw/2+.045),top-.07,l/2-.62],'duvet'),
        box(`OliveThrowDrape${tag}`,[.02,.28,.30],[side*(mw/2+.065),top-.07,-.20],'olive'),
        // Two drawers on each long side, drawn as shadow gaps.
        box(`DrawerTopGap${tag}`,[.003,.006,l-.04],[side*(w/2+.0005),h-.045,0],'gap'),
        box(`DrawerDivideGap${tag}`,[.003,h-.06,.006],[side*(w/2+.0005),(h-.05)/2,0],'gap'),
        pillow(`WhitePillow${tag}`,[.33,.075,.21],[side*.37,top+.07,-l/2+.36],-12,'sheet'),
        pillow(`TanCushion${tag}`,[.27,.22,.06],[side*.33,top+.24,-l/2+.20],-22,'tan'),
        pillow(`OliveCushion${tag}`,[.33,.25,.06],[side*.36,top+.26,-l/2+.12],-14,'olive'));
    }
    return parts;
  },
  // Doors face +Z. Seen from the front, the open bay with drawers is at the left (-X) end.
  'wardrobe-white-oak-268'(def){
    const [w,h,d]=def.size_m,bay=w/def.bays,low=def.lower_height_m,kick=.08,front=d/2,gap=.004;
    const x=i=>-w/2+bay*(i+.5),left=x(0),parts=[
      box('OakPlinth',[w,kick,d-.04],[0,kick/2,-.02],'oak'),
      // The oak carcass shows as fine lines between the door fronts.
      box('OakCarcass',[bay*5,low-kick,d-.02],[bay/2,(low+kick)/2,-.01],'oak'),
      box('OakUpperCarcass',[w,h-low,d-.02],[0,(h+low)/2,-.01],'oak'),
      box('OakOpenBayBack',[bay,low-kick,.02],[left,(low+kick)/2,-d/2+.01],'oak'),
      box('OakOpenBaySide',[.02,low-kick,d],[-w/2+.01,(low+kick)/2,0],'oak'),
      box('OakOpenBayFloor',[bay,.80-kick,d-.02],[left,(.80+kick)/2,-.01],'oak'),
      box('OakOpenBayShelf',[bay-.02,.02,d-.02],[left+.01,1.80,-.01],'oak'),
      box('DarkHangingRail',[bay-.02,.02,.02],[left+.01,1.72,0],'rail'),
      box('GreyHangingCoat',[.05,.78,.40],[left-.07,1.31,.02],'grey'),
      box('WhiteHangingShirt',[.05,.70,.38],[left+.07,1.35,.02],'sheet'),
      box('GreyStorageBox',[bay*.55,.16,.30],[left,1.89,.05],'grey')
    ];
    for(let i=0;i<3;i++)parts.push(box(`WhiteDrawerFront_${i+1}`,[bay-.02-gap,.72/3-gap,.02],[left+.01,kick+.72/3*(i+.5),front-.01],'door'));
    for(let i=1;i<def.bays;i++){
      parts.push(box(`WhiteDoor_${i}`,[bay-gap,low-kick-gap,.02],[x(i),(low+kick)/2,front-.01],'door'));
      // Finger grooves on the meeting edges of the two door pairs.
      if(i===2||i===4)parts.push(box(`OakDoorPull_${i}`,[.008,.90,.004],[x(i)+bay/2-.012,1.05,front-.001],'oak'));
    }
    for(let i=0;i<def.bays;i++)parts.push(box(`FabricUpperDoor_${i+1}`,[bay-gap,h-low-.01-gap,.02],[x(i),(h+low+.01)/2,front-.01],'fabric'));
    return parts;
  },
  // The front faces +Z; the back goes against the wall.
  'headboard-panel-oak-230'(def){
    const [w,h,d]=def.panel_m;
    return [
      box('OakFrontPanel',[w,h,.02],[0,h/2,d/2-.01],'oak'),
      box('OakBackFrame',[w,h-.025,d-.02],[0,(h-.025)/2,-.01],'oak'),
      // On the ledge behind the front panel, so the glow washes up the wall.
      box('RecessedWarmBulb',[w-.10,.008,.02],[0,h-.021,-.015],'bulb')
    ];
  }
};
const flat=png(1,1,Buffer.from([128,128,255])),round=v=>Math.round(v*1e6)/1e6;
for(const id of Object.keys(builders)){
  const def=JSON.parse(fs.readFileSync(path.join(pack,`source/${id}.json`),'utf8')),meshes=builders[id](def);
  const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
  for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
  // Origin at the bottom centre of the bounds, as the application places models.
  const origin=[(lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2];
  for(const m of meshes)m.pos=m.pos.map(p=>p.map((v,i)=>v-origin[i]));
  const size=hi.map((v,i)=>round(v-lo[i]));
  def.dimensions_m=size;
  if(def.properties.can_sit){
    // Sit on the mattress at the foot end, facing away from the headboard.
    const [w,h,l]=def.frame_m,[mw,mh]=def.mattress_m,back=l/2-.45-origin[2];
    Object.assign(def.properties,{seat_height_ratio:round((h+mh)/size[1]),seat_width_ratio:round(mw/size[0]),seat_back_ratio:round(back/size[2]),seat_depth_ratio:round(.45/size[2])});
  }
  if(def.properties.light){
    const strip=meshes.find(m=>m.name==='RecessedWarmBulb').pos,mid=i=>(Math.min(...strip.map(p=>p[i]))+Math.max(...strip.map(p=>p[i])))/2;
    def.properties.light.position_ratio=[0,round(mid(1)/size[1]),round(mid(2)/size[2])];
  }
  const bytes=encodeGlb(def,meshes,Object.values(palette),[flat,flat]),dest=path.join(pack,`models/${id}.glb`);
  if(check){if(!fs.existsSync(dest)||!fs.readFileSync(dest).equals(bytes))throw Error(`Outdated ${id}.glb`);}
  else fs.writeFileSync(dest,bytes);
  console.log(`${check?'Verified':'Built'} ${id}.glb (${bytes.length} bytes), ${size.join(' x ')} m`);
}
