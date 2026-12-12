// Ceiling pendants. PendantCanopy* stays at the ceiling, PendantCord stretches and
// every other part hangs with the shade, so the application can vary the cord length.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const check=process.argv.includes('--check'),canopyHeight=.05;
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
// Profiles are [radius, height] pairs; the surface faces right of the direction of travel.
function lathe(name,profile,material,segments=64){
  const pos=[],norm=[],uv=[],ind=[];
  for(let j=0;j<profile.length;j++)for(let i=0;i<=segments;i++){
    const a=i*Math.PI*2/segments,[r,y]=profile[j],p0=profile[Math.max(0,j-1)],p1=profile[Math.min(profile.length-1,j+1)];
    const n=unit([p1[1]-p0[1],p0[0]-p1[0]]);
    pos.push([r*Math.cos(a),y,r*Math.sin(a)]);norm.push([n[0]*Math.cos(a),n[1],n[0]*Math.sin(a)]);uv.push([i/segments,j/(profile.length-1)]);
    if(j<profile.length-1&&i<segments){const b=j*(segments+1)+i,c=b+segments+1;ind.push(b,c,b+1,b+1,c,c+1);}
  }
  return {name,pos,norm,uv,ind,material};
}
function merge(name,parts){
  const out={name,pos:[],norm:[],uv:[],ind:[],material:parts[0].material};
  for(const p of parts){const base=out.pos.length;out.pos.push(...p.pos);out.norm.push(...p.norm);out.uv.push(...p.uv);out.ind.push(...p.ind.map(i=>i+base));}
  return out;
}
// Repeating interior points gives each straight segment its own normal: a crisp edge.
const crisp=profile=>profile.flatMap((p,i)=>i&&i<profile.length-1?[p,p]:[p]);
const arc=(cx,cy,r,from,to,steps)=>Array.from({length:steps+1},(_,i)=>{const a=(from+(to-from)*i/steps)*Math.PI/180;return [cx+r*Math.cos(a),cy+r*Math.sin(a)];});
const ring=(name,radius,y,thickness,material)=>lathe(name,arc(radius,y,thickness,-180,180,8).map(([r,h])=>[Math.max(r,.0005),h]),material,64);
// Folded paper: flat facets between alternating outer and inner radii.
function pleats(name,outer,inner,y0,y1,count,material,phase){
  const pos=[],norm=[],uv=[],ind=[];
  for(let i=phase;i<count*2;i+=2){
    const a0=i*Math.PI/count,a1=(i+1)*Math.PI/count,r0=i%2?inner:outer,r1=i%2?outer:inner;
    const p0=[r0*Math.cos(a0),r0*Math.sin(a0)],p1=[r1*Math.cos(a1),r1*Math.sin(a1)];
    const n=unit([p1[1]-p0[1],0,-(p1[0]-p0[0])]),base=pos.length;
    pos.push([p0[0],y0,p0[1]],[p1[0],y0,p1[1]],[p0[0],y1,p0[1]],[p1[0],y1,p1[1]]);
    norm.push(n,n,n,n);uv.push([i/2,0],[(i+1)/2,0],[i/2,1],[(i+1)/2,1]);ind.push(base,base+2,base+1,base+1,base+2,base+3);
  }
  return {name,pos,norm,uv,ind,material};
}
const bulb=(y,r)=>lathe('RecessedWarmBulb',arc(0,y,r,-90,90,12).map(([x,h])=>[Math.max(x,.0005),h]),'bulb',32);
const cord=(from,to,material)=>lathe('PendantCord',[[.0035,from],[.0035,to]],material,12);
// glTF colour factors are linear, so they are darker than the sRGB colours they display as.
const palette={
  white:{name:'White plastic',pbrMetallicRoughness:{baseColorFactor:[.93,.93,.91,1],metallicFactor:0,roughnessFactor:.55}},
  paper:{name:'Rice paper',pbrMetallicRoughness:{baseColorFactor:[.97,.96,.92,1],metallicFactor:0,roughnessFactor:.95}},
  wire:{name:'Paper over wire rib',pbrMetallicRoughness:{baseColorFactor:[.80,.79,.74,1],metallicFactor:0,roughnessFactor:.9}},
  black:{name:'Black plastic',pbrMetallicRoughness:{baseColorFactor:[.02,.022,.025,1],metallicFactor:0,roughnessFactor:.5}},
  enamel:{name:'White enamel',pbrMetallicRoughness:{baseColorFactor:[.92,.93,.92,1],metallicFactor:.1,roughnessFactor:.22}},
  reflector:{name:'White reflector interior',pbrMetallicRoughness:{baseColorFactor:[.95,.95,.93,1],metallicFactor:0,roughnessFactor:.5}},
  sage:{name:'Grey-green lacquer',pbrMetallicRoughness:{baseColorFactor:[.38,.46,.41,1],metallicFactor:0,roughnessFactor:.5},doubleSided:true},
  pleat:{name:'Pleated white shade',pbrMetallicRoughness:{baseColorFactor:[.96,.96,.94,1],metallicFactor:0,roughnessFactor:.9},doubleSided:true},
  fold:{name:'Pleated shade fold',pbrMetallicRoughness:{baseColorFactor:[.80,.81,.79,1],metallicFactor:0,roughnessFactor:.9},doubleSided:true},
  // Low metallic values: the application's renderer has no reflections to show on a pure metal.
  chrome:{name:'Polished chrome',pbrMetallicRoughness:{baseColorFactor:[.80,.82,.84,1],metallicFactor:.3,roughnessFactor:.15}},
  sageGloss:{name:'Grey-green enamel',pbrMetallicRoughness:{baseColorFactor:[.19,.28,.24,1],metallicFactor:.1,roughnessFactor:.22}},
  cream:{name:'Cream interior',pbrMetallicRoughness:{baseColorFactor:[.93,.91,.84,1],metallicFactor:0,roughnessFactor:.5}},
  brass:{name:'Brass fitting',pbrMetallicRoughness:{baseColorFactor:[.51,.30,.06,1],metallicFactor:.3,roughnessFactor:.3}},
  graphite:{name:'Dark grey lacquer',pbrMetallicRoughness:{baseColorFactor:[.07,.07,.075,1],metallicFactor:0,roughnessFactor:.6}},
  bulb:{name:'Warm bulb diffuser',pbrMetallicRoughness:{baseColorFactor:[1,.80,.48,1],metallicFactor:0,roughnessFactor:.4}}
};
// Each builder returns parts with the shade resting on y=0 and the ceiling at shade height + cord length.
const builders={
  'paper-globe-pendant-45'(def){
    const r=def.shade_diameter_m/2,top=def.shade_height_m+def.cord_length_m,open=r*.16,lift=Math.sqrt(r*r-open*open);
    const ribs=[];for(let i=0;i<19;i++){const a=(-76+152*i/18)*Math.PI/180;ribs.push(ring('rib',r*Math.cos(a)+.0006,r+r*Math.sin(a),.0014,'wire'));}
    return [
      lathe('PendantCanopy',[[.0035,top-canopyHeight],...arc(0,0,1,-90,0,10).map(([x,y])=>[.046*x,top+canopyHeight*y]).slice(1)],'white'),
      cord(r+lift,top-canopyHeight+.004,'white'),
      lathe('GlowPaperShade',arc(0,r,r,-90,90,32).map(([x,y])=>[Math.max(x,.0005),y]),'paper',64),
      merge('GlowPaperShadeRibs',ribs),
      merge('GlowShadeOpeningRings',[ring('top',open,r+lift,.003,'white'),ring('bottom',open,r-lift,.003,'white')]),
      bulb(r,.03)
    ];
  },
  'metal-pendant-white-38'(def){
    const d=def.shade_diameter_m,h=def.shade_height_m,top=h+def.cord_length_m;
    const outer=[[.5,0],[.488,.03],[.39,.105],[.25,.19],[.19,.215],[.18,.25],[.15,.3],[.09,.345],[.05,.37]].map(([r,y])=>[r*d,y*d]);
    return [
      lathe('PendantCanopy',crisp([[.0035,top-canopyHeight],[.03,top-canopyHeight],[.045,top]]),'black'),
      cord(h-.004,top-canopyHeight+.002,'black'),
      lathe('EnamelShade',outer,'enamel'),
      lathe('WhiteShadeInterior',outer.map(([r,y])=>[r-.0015,y]).reverse(),'reflector'),
      ring('BlackShadeRim',d/2-.0025,.0025,.0025,'black'),
      lathe('BlackLampSocket',crisp([[.055*d,.37*d],[.03*d,h],[.0035,h]]),'black'),
      bulb(h*.38,d*.075)
    ];
  },
  'chrome-neck-pendant-white-38'(def){
    const d=def.shade_diameter_m,h=def.shade_height_m,top=h+def.cord_length_m,r=d/2;
    // A shallow white cone under a tall flared chrome neck.
    const outer=[[r,0],[r-.003,.008],[.075,.078],[.058,.092]];
    const neck=[[.058,.092],[.052,.100],[.036,.112],[.024,.132],[.021,.150],[.023,.170],[.028,h-.004],[.027,h]];
    return [
      lathe('PendantCanopy',[[.0035,top-canopyHeight-.004],...crisp([[.012,top-canopyHeight-.004],[.03,top-canopyHeight],[.045,top]])],'white'),
      cord(h-.004,top-canopyHeight,'white'),
      lathe('EnamelShade',outer,'enamel'),
      lathe('WhiteShadeInterior',outer.map(([x,y])=>[x-.0015,y]).reverse(),'reflector'),
      lathe('ChromeNeck',neck,'chrome'),
      lathe('ChromeNeckTop',[[.027,h],[.0035,h]],'chrome'),
      bulb(.05,d*.07)
    ];
  },
  'bell-pendant-sage-28'(def){
    const h=def.shade_height_m,top=h+def.cord_length_m,r=def.shade_diameter_m/2;
    // Near-vertical sides rounding over to a short neck, with a brass cord grip.
    const outer=[[r,0],[r,.012],[r-.002,.05],[r-.012,.10],[r-.032,.15],[r-.06,.185],[.058,.205],[.046,.212],[.043,.252],[.03,.264]];
    return [
      lathe('PendantCanopy',[[.006,top-canopyHeight],...arc(0,0,1,-90,0,10).map(([x,y])=>[.046*x,top+canopyHeight*y]).slice(1)],'sageGloss'),
      lathe('PendantCanopyBrass',crisp([[.0035,top-canopyHeight-.008],[.006,top-canopyHeight-.008],[.006,top-canopyHeight+.002]]),'brass'),
      cord(h-.004,top-canopyHeight-.006,'graphite'),
      lathe('EnamelShade',outer,'sageGloss'),
      lathe('WhiteShadeInterior',outer.slice(0,7).map(([x,y])=>[x-.0015,y]).reverse(),'cream'),
      lathe('BrassCordGrip',crisp([[.03,.264],[.011,.264],[.009,h-.006],[.0045,h],[.0035,h]]),'brass'),
      bulb(.10,.03)
    ];
  },
  'pendant-dark-grey-22'(def){
    const h=def.shade_height_m,top=h+def.cord_length_m,r=def.shade_diameter_m/2;
    // A straight neck flaring into a wide mouth.
    const outer=[[r,0],[r,.008],[r-.004,.04],[r-.018,.085],[r-.038,.125],[.06,.15],[.057,.165],[.057,.25],[.052,.258],[.012,h]];
    return [
      lathe('PendantCanopy',crisp([[.0035,top-canopyHeight],[.03,top-canopyHeight],[.045,top]]),'graphite'),
      cord(h-.004,top-canopyHeight+.002,'graphite'),
      lathe('LacquerShade',[...outer,[.0035,h]],'graphite'),
      lathe('WhiteShadeInterior',outer.slice(0,8).map(([x,y])=>[x-.0015,y]).reverse(),'reflector'),
      bulb(.09,.028)
    ];
  },
  'pleated-drum-pendant-38'(def){
    const r=def.shade_diameter_m/2,h=def.shade_height_m,top=h+def.cord_length_m,body=.125;
    return [
      lathe('PendantCanopy',[[.0035,top-canopyHeight-.006],[.012,top-canopyHeight-.006],[.012,top-canopyHeight],[.034,top-canopyHeight],...arc(.034,top-canopyHeight+.008,.008,-90,0,6).slice(1),[.042,top]],'sage'),
      cord(h-.004,top-canopyHeight-.004,'white'),
      pleats('GlowPleatedShade',r-.002,r-.008,.012,body-.012,72,'pleat',0),
      pleats('GlowPleatFolds',r-.002,r-.008,.012,body-.012,72,'fold',1),
      lathe('SageBottomFrame',crisp([[r-.03,.004],[r-.03,0],[r,0],[r,.014],[r-.008,.014]]),'sage'),
      lathe('SageTopFrame',crisp([[r-.008,body-.014],[r,body-.014],[r,body],[.04,body],[.04,body+.01],[.011,body+.01],[.011,h-.012],[.0045,h],[.0035,h]]),'sage'),
      lathe('GlowDiffuser',[[r-.03,.004],[.0005,.004]],'pleat'),
      bulb(body*.5,.03)
    ];
  }
};
const flat=png(1,1,Buffer.from([128,128,255]));
for(const id of Object.keys(builders)){
  const def=JSON.parse(fs.readFileSync(path.join(pack,`source/${id}.json`),'utf8'));
  const names=Object.keys(palette),meshes=builders[id](def).map(m=>({...m,material:names.indexOf(m.material)}));
  const height=Math.round((def.shade_height_m+def.cord_length_m)*1e6)/1e6;
  def.dimensions_m=[def.shade_diameter_m,height,def.shade_diameter_m];
  // The emitter ratio is a fallback; the application binds the light to RecessedWarmBulb.
  const lamp=meshes.find(m=>m.name==='RecessedWarmBulb').pos.map(p=>p[1]);
  def.properties.light.position_ratio=[0,Math.round((Math.min(...lamp)+Math.max(...lamp))/2/height*1e6)/1e6,0];
  def.properties.hanging={shade_height_m:def.shade_height_m,shade_diameter_m:def.shade_diameter_m};
  const bytes=encodeGlb(def,meshes,Object.values(palette),[flat,flat]),dest=path.join(pack,`models/${id}.glb`);
  if(check){if(!fs.existsSync(dest)||!fs.readFileSync(dest).equals(bytes))throw Error(`Outdated ${id}.glb`);}
  else fs.writeFileSync(dest,bytes);
  console.log(`${check?'Verified':'Built'} ${id}.glb (${bytes.length} bytes), ${def.dimensions_m.join(' x ')} m`);
}
