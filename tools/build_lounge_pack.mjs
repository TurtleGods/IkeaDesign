// Rebuild the complete furniture collection and a deterministic data-only MOD ZIP.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
import {zip} from './furniture_assets.mjs';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const pack=path.join(root,'model-packs/lounge');
const check=process.argv.includes('--check');
// The original sofa builder also retains its immutable 1.1.0 archive.
execFileSync(process.execPath,[path.join(root,'tools/build_sofa_pack.mjs'),'--model-only',...(check?['--check']:[])],{cwd:root,stdio:'inherit'});
for(const script of ['build_chair.mjs','build_rug.mjs','build_lamp.mjs','build_round_table.mjs','build_shell_chair.mjs','build_tv_stand.mjs','build_storage_collection.mjs','build_office_chair.mjs','build_pendants.mjs','build_bedroom.mjs','build_coffee_machine.mjs','build_light_channels.mjs','build_microwave.mjs','build_kitchen_appliances.mjs'])execFileSync(process.execPath,[path.join(root,'tools',script),...(check?['--check']:[])],{cwd:root,stdio:'inherit'});
const sources=['sofa-230.json','chair-orange-63.json','rug-striped-240.json','floor-lamp-blue-182.json','round-table-oak-105.json','shell-chair-oak-52.json','tv-stand-white-160.json','drawer-white-69.json','storage-white-70.json','shelf-black-63.json','desk-white-142.json','wall-shelf-oak-101.json','office-chair-cognac-64.json','rug-blue-black-60x90.json','paper-globe-pendant-45.json','metal-pendant-white-38.json','pleated-drum-pendant-38.json','chrome-neck-pendant-white-38.json','bell-pendant-sage-28.json','pendant-dark-grey-22.json','platform-bed-oak-152.json','headboard-panel-oak-230.json','wardrobe-white-oak-268.json','espresso-machine-steel-23.json','light-channel-up-wall-100.json','light-channel-up-curved-100.json','light-channel-down-corner-100.json','light-channel-up-corner-100.json','microwave-black-47.json','kettle-white-23.json','oven-black-46.json'];
const entries=[],files=[];
for(const source of sources){
  const bytes=fs.readFileSync(path.join(pack,'source',source)),def=JSON.parse(bytes),file=`models/${def.id}.glb`,model=fs.readFileSync(path.join(pack,file));
  const meta=JSON.parse(model.subarray(20,20+model.readUInt32LE(12)).toString()).extras;
  entries.push({id:def.id,name:def.name,file,dimensions_m:meta.dimensions_m,sha256:createHash('sha256').update(model).digest('hex'),properties:meta.homeform_properties,accuracy:'visual approximation'});
  files.push([file,model],[`source/${source}`,Buffer.from(JSON.stringify(def,null,2)+'\n')]);
}
execFileSync(process.execPath,[path.join(root,'tools/build_reference_living.mjs'),...(check?['--check']:[])],{cwd:root,stdio:'inherit'});
for(const model of JSON.parse(fs.readFileSync(path.join(pack,'reference-living-entries.json'),'utf8'))){
  entries.push(model);
  files.push([model.file,fs.readFileSync(path.join(pack,model.file))]);
  const source=`source/${model.id}.json`;
  files.push([source,fs.readFileSync(path.join(pack,source))]);
}
const manifest={format:'homeform-model-pack-v1',id:'homeform-lounge',version:'1.10.0',name:'居家家具套件',models:entries};
const catalog=Buffer.from(JSON.stringify(manifest,null,2)+'\n');
const readme=Buffer.from(fs.readFileSync(path.join(pack,'README.md'),'utf8').replace(/\r\n/g,'\n'));
function save(file,bytes){const dest=path.join(pack,file);if(check){if(!fs.readFileSync(dest).equals(bytes))throw Error(`Outdated ${file}`);}else fs.writeFileSync(dest,bytes);}
save('catalog.json',catalog);
save(`Homeform-Lounge-${manifest.version}.zip`,zip([['catalog.json',catalog],...files,['README.md',readme]]));
console.log(`${check?'Verified':'Built'} Homeform-Lounge-${manifest.version}.zip: ${entries.length} furniture models`);
