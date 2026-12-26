(() => {
  'use strict';
  const scene = document.querySelector('.dock-strip');
  const base = scene.querySelector('.dock-base'), divider = scene.querySelector('.dock-split');
  const tip = scene.querySelector('.dock-label'), reset = document.getElementById('resetDock');
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const liveEl = document.getElementById('dockLive');
  const live = text => { if (liveEl) liveEl.textContent = text; };
  const initial = [...scene.querySelectorAll('.sample-icon')].map(button => ({
    button, art: button.querySelector('img'), size:1, velocity:0, height:0, speed:0,
    pos:0, target:0
  }));
  const centers = [383,467,551,635,719,827,911];
  const order = initial.slice();
  const pct = n => (n/10.24)+'%', unit = n => (n/10.24)+'cqw';
  const limit = (x,a,b) => Math.min(b,Math.max(a,x));
  let pointer=null, previous=null, filtered=null, hot=null, press=null, drag=null;
  let frame=0, lastTime=0, hold=0, hoverEnd=0, demo=0, touched=false;
  const schedule = () => {if(!frame) frame=requestAnimationFrame(draw)};
  function nearest(x){
    return centers.reduce((best,c,i) => Math.abs(x-c)<Math.abs(x-centers[best]) ? i : best,0);
  }
  function point(e){
    const box=scene.getBoundingClientRect();
    return [(e.clientX-box.left)*1024/box.width,(e.clientY-box.top)*340/box.height];
  }
  function aim(x) {
    if (x===null) filtered=previous=null;
    pointer=x;
    schedule();
  }
  function interact(){touched=true; demo=0; clearTimeout(hoverEnd)}
  // VineDock 1.0.10: TrackPointer, ScaleSpring.Step and StepBounce.
  function draw(now){
    frame=0;
    const dt=lastTime?limit((now-lastTime)/1000,.001,.05):1/60;
    lastTime=now;
    if(demo){
      const t=(now-demo)/1500;
      if(t>=1 || reduced.matches){demo=0; pointer=null}
      else pointer=467+252*(.5-.5*Math.cos(Math.PI*limit(t*1.25,0,1)));
    }
    const active=pointer!==null;
    const sweep=active&&previous!==null&&!drag?Math.min(1,Math.abs(pointer-previous)/72*.016/Math.max(.004,dt)):0;
    if(!active || filtered===null || reduced.matches || Math.abs(pointer-filtered)>288) filtered=pointer;
    else{
      const dx=pointer-filtered, tau=.014/(1+2*Math.min(1,Math.abs(dx)/72));
      filtered+=dx*(1-Math.exp(-dt/tau));
      if(Math.abs(pointer-filtered)<.05)filtered=pointer;
    }
    previous=pointer;
    let moving=!!demo || filtered!==pointer;
    const omega=26*(1+.46*sweep), damping=2*(.9+.1*sweep)*omega;
    const steps=Math.ceil(dt*240), h=dt/steps;
    let total=96;
    order.forEach((item,i)=>{
      const t=active?Math.min(1,Math.abs(filtered-centers[i])/(72*2.2)):1;
      const goal=drag?(drag===item?1.15:1):1+.75*(1-t*t*t*(10+t*(6*t-15)));
      if(reduced.matches || (Math.abs(goal-item.size)<.002 && Math.abs(item.velocity)<.008)){
        item.size=goal;item.velocity=0;
      }else{
        for(let j=0;j<steps;j++){
          item.velocity+=(omega*omega*(goal-item.size)-damping*item.velocity)*h;
          item.size+=item.velocity*h;
        }
        moving=true;
      }
      if(item.speed || item.height){
        item.height+=(item.speed-1300*dt)*dt;item.speed-=2600*dt;
        if(item.height<=0){item.height=0;item.speed*=-.55;if(item.speed<50)item.speed=0}
        moving=true;
      }
      total+=72*item.size;
    });
    // Keep the plate centred on the original sample and the lower edge fixed.
    let left=647-total/2;
    base.style.left=pct(left-18); base.style.width=pct(total+36);
    hot=active&&!drag?order[nearest(pointer)]:null;
    order.forEach((item,i)=>{
      const width=72*item.size;
      let x=left+width/2;
      item.target=x;
      if(item===drag)x=limit(pointer,330,972);
      if(!item.pos || item===drag || reduced.matches || !drag && !item.shifting) item.pos=x;
      else {
        item.pos+=(x-item.pos)*(1-Math.exp(-30*dt));
        if(Math.abs(item.pos-x)<.15){item.pos=x;item.shifting=false}else moving=true;
      }
      item.button.style.left=pct(item.pos);
      item.art.style.transform='translateY('+unit(-item.height-(item===drag?18:0))+') scale('+item.size+')';
      if(i===4)divider.style.left=pct(left+width+18);
      left+=width+(i===4?36:12);
    });
    tip.hidden=!hot;
    if(hot){
      const name=hot.button.getAttribute('aria-label');
      if(tip.textContent!==name)tip.textContent=name;
      tip.style.left=pct(hot.pos);
      tip.style.bottom=unit(60+72*hot.size+hot.height);
    }
    if(moving)schedule();else lastTime=0;
  }
  function move(e){
    if(press&&e.pointerId!==press.id)return;
    if(e.pointerType!=='mouse'&&!press)return;
    const [x,y]=point(e);
    interact();
    if(press&&Math.abs(press.x-x)>7){press.moved=true;clearTimeout(hold)}
    if(drag){
      const i=order.indexOf(drag), j=nearest(x);
      if(i!==j){order.splice(i,1);order.splice(j,0,drag);order.forEach(b=>b.shifting=true)}
    }
    aim(drag||press||(x>=300&&x<=1000&&y>=143&&y<=330)?limit(x,383,911):null);
  }
  scene.addEventListener('pointermove',move);
  scene.addEventListener('pointerleave',e=>{if(!press&&e.pointerType==='mouse')aim(null)});
  scene.addEventListener('pointerdown',e=>{
    if(e.button!==0||press)return;
    const [x,y]=point(e);
    if(x<295||x>1003||y<143||y>330)return;
    interact();
    const item=hot && Math.abs(hot.pos-x)<36*hot.size ? hot : order.find(b=>b.button.contains(e.target))||order[nearest(x)];
    press={id:e.pointerId,item,x,moved:false};
    scene.setPointerCapture(e.pointerId);aim(x);
    hold=setTimeout(()=>{
      if(!press||press.moved)return;
      press.order=order.slice();
      drag=item;item.button.classList.add('grab');schedule();
    },380);
  });
  function bounce(item){if(!reduced.matches){item.speed=322;item.height=0;schedule()}}
  function activate(item){
    bounce(item);
    const tool=item.button.dataset.tool;
    if(tool==='desktop') document.querySelector('[data-feature-link="desktop"]').click();
    else if(tool==='sort'||tool==='music'||tool==='folder'){
      const key=tool==='music'?'0':'3';
      const button=document.querySelector('[data-feature="'+key+'"]');
      button.click();
      const area=document.getElementById(tool==='sort'?'layout-demo':button.getAttribute('aria-controls'));
      area.scrollIntoView({block:'center'});
      (tool==='sort'?document.getElementById('layoutShuffle'):button).focus({preventScroll:true});
    }else if(tool==='game'){
      const toggle=document.getElementById('standbyToggle');
      toggle.scrollIntoView({block:'center'});
      toggle.focus({preventScroll:true});
    }else live('仅展示工具位置，网页不会截屏或录屏。');
  }
  function finish(e,cancel){
    if(!press||press.id!==e.pointerId)return;
    clearTimeout(hold);
    if(drag){
      if(cancel && press.order)order.splice(0,order.length,...press.order);
      drag.button.classList.remove('grab');drag.shifting=true;drag=null;
      order.forEach(b=>scene.insertBefore(b.button,tip));
      reset.hidden=order.every((item,i)=>item===initial[i]);
    }else if(!cancel&&!press.moved)activate(press.item);
    press=null;
    const [x,y]=point(e);
    if(cancel||x<300||x>1000||y<143||y>330)aim(null);
    else if(e.pointerType!=='mouse')hoverEnd=setTimeout(()=>aim(null),900);
    schedule();
  }
  scene.addEventListener('pointerup',e=>finish(e,false));
  for(const type of ['pointercancel','lostpointercapture'])scene.addEventListener(type,e=>finish(e,true));
  scene.addEventListener('contextmenu',e=>{if(press||e.target.closest('button'))e.preventDefault()});
  for(const item of initial){
    const b=item.button;
    b.addEventListener('focus',()=>{if(!press&&b.matches(':focus-visible')){interact();aim(centers[order.indexOf(item)]);live(b.getAttribute('aria-label')+'，第 '+(order.indexOf(item)+1)+' 个，共 7 个；方向键切换，Shift 加方向键排序，回车确认');}});
    b.addEventListener('blur',()=>{if(!press)aim(null)});
    b.addEventListener('click',e=>{if(!e.detail){interact();aim(centers[order.indexOf(item)]);activate(item)}});
    b.addEventListener('keydown',e=>{
      if(e.key==='Escape'){aim(null);live('');return;}
      if(e.key==='ArrowLeft'||e.key==='ArrowRight'){
        e.preventDefault();
        const from=order.indexOf(item), next=(from+(e.key==='ArrowRight'?1:6))%7;
        if(e.shiftKey){
          order.splice(from,1);order.splice(next,0,item);
          order.forEach(it=>{scene.insertBefore(it.button,tip);it.shifting=true});
          reset.hidden=order.every((it,i)=>it===initial[i]);
          item.button.focus({preventScroll:true});aim(centers[next]);
          live(b.getAttribute('aria-label')+' 已移动到第 '+(next+1)+' 位');
        }else order[next].button.focus();
        return;
      }
      if(e.key==='Home'||e.key==='End'){
        e.preventDefault();
        order[e.key==='Home'?0:6].button.focus();
        return;
      }
      if(e.key==='Enter'||e.key===' '){
        e.preventDefault();
        interact();aim(centers[order.indexOf(item)]);activate(item);
      }
    });
  }
  reset.onclick=()=>{
    order.splice(0,7,...initial);
    for(const b of order){scene.insertBefore(b.button,tip);b.shifting=true}
    reset.hidden=true;
    if(reset.matches(':focus')||document.activeElement===document.body) initial[0].button.focus({preventScroll:true});
    aim(null);
    live('顺序已恢复为默认排列');
  };
  // One short demonstration on first view. No idle animation loop.
  const observer=new IntersectionObserver(entries=>{
    if(entries[0].intersectionRatio<.6)return;
    observer.disconnect();
    if(!touched&&!reduced.matches){demo=performance.now();schedule()}
  },{threshold:.6});
  observer.observe(scene);schedule();
})();
