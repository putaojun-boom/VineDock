// Run from the repository root: node tests/WebAcceptance.cjs
// Offline website behavior only. No installer or application is launched.
const {chromium}=require("playwright"),path=require("path"),{pathToFileURL}=require("url");
(async()=>{
const b=await chromium.launch({executablePath:process.env.CHROME_PATH||"C:/Program Files/Google/Chrome/Application/chrome.exe",args:['--disable-gpu']});
let failures=0;
try{for(const width of [1366,768,844,430,390,360,320]){
 const mobile=width<500||width===844;
 const viewport={width,height:width===844?390:820};
 const p=await b.newPage({viewport,reducedMotion:"reduce",hasTouch:mobile,isMobile:mobile});
 const errors=[];
 p.on('pageerror',e=>errors.push(e.message));
 p.on('requestfailed',r=>{if(r.url().startsWith('file:'))errors.push(r.url().split('/').pop())});
 p.setDefaultTimeout(3000);
 await p.route("**/*",r=>r.request().url().startsWith("file:")?r.continue():r.abort());
 let confirm=false;p.on("dialog",d=>confirm?d.accept():d.dismiss());
 const go=async s=>mobile?await p.locator(s).tap():await p.locator(s).click();
 const ok=(x,label)=>{console.log(width,(x?'PASS':'FAIL'),label);if(!x)failures++};
 const selected=async k=>await p.locator('[data-feature][aria-pressed=true]').count()===1&&await p.locator('[data-feature="'+k+'"]').getAttribute('aria-pressed')==='true'&&await p.locator('#feature-'+k).isVisible();
 const order=()=>p.locator('.ld-icon').evaluateAll(ns=>ns.map(n=>n.dataset.key).join(','));
 const lock=()=>p.locator('#layoutLock').getAttribute('aria-pressed');
 try{
 await p.goto(pathToFileURL(path.resolve(process.env.VINEDOCK_SITE_DIR||'docs','index.html')).href);
 const metrics=await p.evaluate(()=>({overflow:document.documentElement.scrollWidth-innerWidth,
   assets:[...document.querySelectorAll('.sample-icon img')].every(img=>img.complete&&img.naturalWidth>0)}));
 ok(metrics.overflow===0&&metrics.assets,'loaded tools without overflow');
 const tools=()=>p.locator('.sample-icon').evaluateAll(nodes=>nodes.map(n=>n.dataset.tool).join(','));
 const firstOrder=await tools();
 await p.locator('[data-tool="capture"]').focus();
 await p.keyboard.press('Enter');
 ok((await p.locator('#dockLive').textContent()).includes('不会截屏'),'H08 keyboard demo notice');
 await p.keyboard.press('ArrowRight');
 ok(await p.evaluate(()=>document.activeElement.dataset.tool==='record'),'H08 keyboard focus');
 await p.keyboard.press('Shift+ArrowRight');
 ok((await tools())!==firstOrder&&await p.locator('#resetDock').isVisible(),'H08 keyboard reorder');
 await p.locator('#resetDock').focus();await p.keyboard.press('Enter');
 ok((await tools())===firstOrder&&await p.locator('#resetDock').isHidden()&&
     await p.evaluate(()=>document.activeElement.dataset.tool==='capture'),'H08 reset order and focus');
 if(await p.locator('#burger').isVisible()){
   await go('#burger');await p.keyboard.press('Escape');
   ok(await p.locator('#burger').getAttribute('aria-expanded')==='false'&&
      await p.evaluate(()=>document.activeElement.id==='burger'),'H08 mobile menu escape');
 }
 await go('[data-tool="desktop"]');ok(await selected('desktop')&&p.url().endsWith('#feature-desktop'),'desktop tool');
 await go('#desktop-switch');ok(await p.locator('#desktop-switch').getAttribute('aria-pressed')==='true','minimize');
 await go('#desktop-switch');ok(await p.locator('#desktop-switch').getAttribute('aria-pressed')==='false','restore');
 for(const id of ['0','1','2','3','desktop']){await go('[data-feature="'+id+'"]');await go('a.brand');await go('.hero-actions .ghost');ok(await selected('desktop'),'H01 '+id)}
 await go('[data-feature="3"]');const sortUrl=p.url();
 await p.reload();ok((await selected('3'))&&!sortUrl.endsWith('#feature-desktop'),'H10 refresh '+sortUrl.split('#').pop());
 await p.goBack();ok(await selected('desktop'),'H10 back');
 await p.goForward();ok(await selected('3'),'H10 forward');
 await go('[data-feature="3"]');const a=await order();
 const protectedState=await p.locator('#layoutSave').isDisabled()&&await p.locator('#layoutShuffle').isEnabled()&&await p.locator('#layoutRestore').isEnabled()&&await lock()==='true';
 ok(protectedState,'H05 lock guards save only');
 if(protectedState){
 await go('#layoutShuffle');const changed=await order();
 await p.locator('#layoutSave').dispatchEvent('click');await go('#layoutRestore');
 ok(a.split(',').length===8&&changed!==a&&await order()===a,'H05 saved order survives locked action');
 await go('#layoutShuffle');await go('#layoutLock');await go('#layoutSave');await go('#layoutRestore');
 ok(await order()===a,'H05 cancelled save keeps snapshot');
 if(await lock()==='true')await go('#layoutLock');
 await go('#layoutShuffle');const c=await order();confirm=true;await go('#layoutSave');
 if(await p.locator('dialog[open]').count())throw Error('Adapt the confirmation step to the new modal');
 await go('#layoutShuffle');await go('#layoutRestore');ok(await order()===c&&await lock()==='true','H05 unlocked save, relock, restore');
 }
 for(const key of ['glass','midnight','mist-day','mist-night','paper','invisible']){
   await go('[data-theme="'+key+'"]');
   await p.locator('#themePreviewImg').evaluate(el=>el.decode());
   ok(await p.locator('#themePreviewImg').getAttribute('src')==='assets/theme-'+key+'.png','theme '+key);
 }
 await go('#standbyToggle');const on=await p.locator('#standbyStage').getAttribute('data-state');
 await go('#standbyToggle');ok(on==='on'&&await p.locator('#standbyStage').getAttribute('data-state')==='off','standby demo');
 ok(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'full page fit');
 ok(!errors.length,'resource and script errors '+errors.join(' '));
 const offline=await b.newPage({viewport,javaScriptEnabled:false});
 try{
   await offline.route("**/*",r=>r.request().url().startsWith("file:")?r.continue():r.abort());
   await offline.goto(pathToFileURL(path.resolve(process.env.VINEDOCK_SITE_DIR||'docs','index.html')).href);
   const setup = offline.locator('a[download^="VineDockSetup-"]');
   ok(await setup.count()>=2&&await setup.first().isVisible()&&
      await setup.evaluateAll(links=>links.every(a=>a.href.startsWith('https://github.com/putaojun-boom/VineDock/releases/download/')&&a.href.endsWith(a.download))),'H09 no-script downloads');
 }finally{await offline.close()}
 }catch(e){failures++;console.error(width,'ERROR',e.message.split('\n')[0])}finally{await p.close()}
}}finally{await b.close()}console.log("Failures:",failures);process.exitCode=failures?1:0
})().catch(e=>{console.error(e);process.exitCode=1})
