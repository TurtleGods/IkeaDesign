// Countertop espresso machine: steel head and base, black column, pressure gauge, portafilter and steam wand.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {png,encodeGlb} from './furniture_assets.mjs';
import {boxMesh} from './solid_parts.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),pack=path.join(root,'model-packs/lounge');
const def=JSON.parse(fs.readFileSync(path.join(pack,'source/espresso-machine-steel-23.json'),'utf8'));
const check=process.argv.includes('--check'),meshes=[];
const sub=(a,b)=>a.map((v,i)=>v-b[i]),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=v=>{const l=Math.hypot(...v);return v.map(c=>c/(l||1));};
// glTF colour factors are linear.
const palette={
  steel:{name:'Brushed stainless steel',pbrMetallicRoughness:{baseColorFactor:[.52,.53,.54,1],metallicFactor:.3,roughnessFactor:.35}},
  black:{name:'Black plastic',pbrMetallicRoughness:{baseColorFactor:[.02,.02,.022,1],metallicFactor:0,roughnessFactor:.4}},
  chrome:{name:'Polished chrome',pbrMetallicRoughness:{baseColorFactor:[.80,.82,.84,1],metallicFactor:.3,roughnessFactor:.15}},
  dial:{name:'White gauge face',pbrMetallicRoughness:{baseColorFactor:[.90,.90,.88,1],metallicFactor:0,roughnessFactor:.5}},
  tank:{name:'Clear water tank',pbrMetallicRoughness:{baseColorFactor:[.55,.62,.66,1],metallicFactor:0,roughnessFactor:.2}},
  red:{name:'Red gauge mark',pbrMetallicRoughness:{baseColorFactor:[.60,.04,.04,1],metallicFactor:0,roughnessFactor:.5}}
};
const names=Object.keys(palette),box=(name,size,center,material)=>meshes.push(boxMesh(name,size,center,names.indexOf(material)));
// A capped cylinder between two points.
function rod(name,a,b,r,material,segments=32){
  const t=unit(sub(b,a)),u=unit(cross(t,Math.abs(t[1])>.9?[1,0,0]:[0,1,0])),v=cross(t,u),pos=[],norm=[],uv=[],ind=[];
  for(const p of [a,b])for(let j=0;j<segments;j++){const angle=j*Math.PI*2/segments,n=u.map((c,k)=>c*Math.cos(angle)+v[k]*Math.sin(angle));pos.push(p.map((c,k)=>c+r*n[k]));norm.push(n);uv.push([j/segments,0]);}
  for(let j=0;j<segments;j++){const k=(j+1)%segments;ind.push(j,k,k+segments,j,k+segments,j+segments);}
  for(const [p,sign]of [[a,-1],[b,1]]){
    const first=pos.length;
    for(let j=0;j<segments;j++){const angle=j*Math.PI*2/segments;pos.push(p.map((c,k)=>c+r*(u[k]*Math.cos(angle)+v[k]*Math.sin(angle))));norm.push(t.map(c=>c*sign));uv.push([.5,.5]);}
    for(let j=1;j<segments-1;j++)ind.push(...(sign>0?[first,first+j,first+j+1]:[first,first+j+1,first+j]));
  }
  meshes.push({name,pos,norm,uv,ind,material:names.indexOf(material)});
}
// The body is 200 mm wide and centred 14 mm left of the overall bounds, leaving room for the knob and wand on the right.
const [width,height,depth]=def.size_m,body=.20,x0=-(width-body)/2,front=depth/2,back=-depth/2;
// Base with drip tray.
box('SteelBase',[body,.045,.19],[x0,.0225,front-.095],'steel');
box('BlackDripTray',[body-.012,.012,.16],[x0,.051,front-.09],'black');
box('SteelDripGrate',[body-.04,.003,.12],[x0,.0585,front-.085],'steel');
// Column and water tank behind the brewing area.
box('BlackColumn',[body-.01,.16,.105],[x0,.125,back+.0825],'black');
box('ClearWaterTank',[body-.02,.215,.03],[x0,.1525,back+.015],'tank');
// Head with the control panel.
box('BlackHeadTrim',[body,.012,.235],[x0,.199,front-.1275],'black');
box('SteelHead',[body,.085,.24],[x0,.2475,front-.13],'steel');
box('BlackCupWarmer',[body-.012,.004,.20],[x0,height-.002,front-.13],'black');
const panel=front-.01;
rod('ChromeGaugeBezel',[x0,.25,panel],[x0,.25,panel+.008],.029,'chrome',48);
rod('WhiteGaugeFace',[x0,.25,panel+.008],[x0,.25,panel+.009],.024,'dial',48);
box('BlackGaugeNeedle',[.018,.002,.001],[x0-.006,.253,panel+.0095],'black');
box('RedGaugeMark',[.003,.012,.001],[x0+.017,.25,panel+.0095],'red');
for(const [tag,x,y]of [['Power',-.062,.25],['Coffee',.062,.262],['Steam',.062,.238]])box(`Chrome${tag}Button`,[.03,.015,.006],[x0+x,y,panel+.003],'chrome');
for(const x of [-.014,0,.014])rod(`IndicatorLamp_${x}`,[x0+x,.214,panel],[x0+x,.214,panel+.001],.002,'black',12);
// Group head and portafilter.
const brew=front-.085;
rod('BlackGroupHead',[x0,.176,brew],[x0,.193,brew],.034,'black',40);
rod('ChromeFilterBasket',[x0,.150,brew],[x0,.176,brew],.03,'chrome',40);
rod('ChromeSpout',[x0,.138,brew],[x0,.150,brew],.012,'chrome',24);
box('BlackFilterHandle',[.024,.022,.07],[x0,.165,brew+.05],'black');
// Steam knob on the right side and the wand in front of it.
const side=x0+body/2;
rod('BlackSteamKnobBase',[side,.25,front-.13],[side+.012,.25,front-.13],.026,'black',40);
rod('ChromeSteamKnob',[side+.012,.25,front-.13],[width/2,.25,front-.13],.02,'chrome',40);
rod('ChromeWandArm',[side-.02,.188,front-.05],[side+.016,.188,front-.04],.005,'chrome',16);
rod('ChromeSteamWand',[side+.016,.188,front-.04],[side+.018,.095,front-.03],.006,'chrome',16);
rod('BlackWandGrip',[side+.016,.185,front-.04],[side+.0165,.165,front-.038],.008,'black',16);
const lo=[Infinity,Infinity,Infinity],hi=lo.map(v=>-v);
for(const m of meshes)for(const p of m.pos)for(let i=0;i<3;i++){lo[i]=Math.min(lo[i],p[i]);hi[i]=Math.max(hi[i],p[i]);}
const origin=[(lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2];
for(const m of meshes)m.pos=m.pos.map(p=>p.map((v,i)=>v-origin[i]));
def.dimensions_m=hi.map((v,i)=>Math.round((v-lo[i])*1e6)/1e6);
const flat=png(1,1,Buffer.from([128,128,255])),bytes=encodeGlb(def,meshes,Object.values(palette),[flat,flat]),dest=path.join(pack,`models/${def.id}.glb`);
if(check){if(!fs.existsSync(dest)||!fs.readFileSync(dest).equals(bytes))throw Error('Outdated espresso machine');}else fs.writeFileSync(dest,bytes);
console.log(`${check?'Verified':'Built'} ${def.id}.glb (${bytes.length} bytes), ${def.dimensions_m.join(' x ')} m`);
