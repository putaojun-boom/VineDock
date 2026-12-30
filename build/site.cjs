// One source of truth for both hosts. No client JavaScript is required to download.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const docs = path.resolve(__dirname, '../docs');
const manifest = require('../docs/site-data.js');
function versionAssets(html) {
  return html.replace(/(style\.css|app\.js|dock\.js)\?v=\w+/g,(_,file)=>file+'?v='+crypto.createHash('sha256').update(fs.readFileSync(path.join(docs,file))).digest('hex').slice(0,12));
}
function render(input, release) {
  const {version:v, date, bytes, sha256:sha, notes}=release;
  if(!/^\d+\.\d+\.\d+$/.test(v)||!/^\d{4}-\d\d-\d\d$/.test(date)||
     !Number.isSafeInteger(bytes)||bytes<4096||!/^[a-f0-9]{64}$/.test(sha)||
     !notes||/[<>&]/.test(notes)) throw Error('Invalid release metadata');
  const size=(bytes/1048576).toFixed(1)+' MiB';
  let html=input.replace(/(下载 |VineDock |VineDockSetup-|VineUninstall-|VineDock-|releases\/(?:download|tag)\/v|data-release="vversion">v|data-release="version">|class="vernum">v)\d+\.\d+\.\d+/g,
     (name,prefix,at)=>input.startsWith('.exe">上一公开版',at+name.length)?name:prefix+v)
    .replace(/(data-release="size">)[^<]+/g,(_,prefix)=>prefix+size)
    .replace(/(class="rel-date">)\d{4}-\d\d-\d\d/,(_,prefix)=>prefix+date)
    .replace(/(id="sha256Value" data-sha=")[a-f0-9]+">[A-F0-9]+/,(_,p)=>p+sha+'">'+sha.toUpperCase())
    .replace(/(class="release-tools">.*?<\/div>\s*<p class="lead">)[^<]+/,(_,p)=>p+notes);
  html=versionAssets(html);
  const expected='VineDockSetup-'+v+'.exe';
  const base='https://github.com/putaojun-boom/VineDock/releases/download/v'+v+'/';
  for(const target of [expected,'VineUninstall-'+v+'.exe','VineDock-'+v+'-Windows.zip','SHA256SUMS.txt'])
    if(!html.includes('href="'+base+target+'"'))throw Error('Missing release link '+target);
  if(html.split('href="'+base+expected+'"').length<3||html.split('download="'+expected+'"').length!==3||
    !html.includes('/downloads/'+expected+'"')||!html.includes('data-sha="'+sha+'">'+sha.toUpperCase())||
    !html.includes('<title>VineDock '+v+' ')||!html.includes('class="vernum">v'+v+'<')||
    !html.includes('class="rel-date">'+date)||!html.includes(notes)||!html.includes(size))throw Error('Incomplete release HTML');
  return html;
}
module.exports=render;
if(require.main===module){
  const checking=process.argv.includes('--check');
  const pages=['index.html','privacy.html','license.html'].map(name=>{
    const target=path.join(docs,name);
    const html=fs.readFileSync(target,'utf8');
    const output=name==='index.html'?render(html,manifest):versionAssets(html);
    if(!output.includes('href="style.css?v=')) throw Error('Missing stylesheet in '+name);
    if(checking && output!==html) throw Error('Stale '+name+'. Run node build/site.cjs');
    return {target,html,output};
  });
  if(checking){
    const trial=render(pages[0].html,{...manifest,version:'99.0.99',sha256:'a'.repeat(64),bytes:8388608});
    if(trial.includes(manifest.version)||trial.includes(manifest.sha256)||!trial.includes('8.0 MiB'))throw Error('Stale metadata in simulation');
  }else for(const {target,html,output} of pages){
    if(html===output) continue;
    const tmp=target+'.new';
    fs.writeFileSync(tmp,output,{flag:'wx'});
    fs.renameSync(tmp,target);
  }
  console.log('Static links verified for v'+manifest.version);
}
