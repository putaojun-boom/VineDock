(function () {
  'use strict';

  /* ---------- 移动端导航 ---------- */
  var burger = document.getElementById('burger');
  var links = document.getElementById('navLinks');
  function setMenu(open) {
    if (!links || !burger) return;
    links.classList.toggle('open', open);
    burger.classList.toggle('active', open);
    burger.setAttribute('aria-expanded', open ? 'true' : 'false');
    burger.setAttribute('aria-label', open ? '关闭导航菜单' : '打开导航菜单');
  }
  if (burger && links) {
    burger.addEventListener('click', function () {
      setMenu(!links.classList.contains('open'));
    });
    links.addEventListener('click', function (e) {
      if (e.target.closest('a')) setMenu(false);
    });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape') setMenu(false);
    });
  }

  /* ---------- 导航栏滚动状态 ---------- */
  var nav = document.getElementById('siteNav');
  function onScroll() {
    if (nav) nav.classList.toggle('scrolled', window.scrollY > 10);
  }
  window.addEventListener('scroll', onScroll, { passive: true });
  onScroll();

  /* ---------- 外观主题选择 ---------- */
  var themeInfo = {
    'glass': ['液态玻璃', '浅色半透明卡片配海蓝强调色，桌面会从卡片下面透出来。'],
    'midnight': ['午夜玻璃', '深蓝夜色配月光蓝强调色，暗色玻璃卡片。'],
    'mist-day': ['雾岛·昼', '暖白底色配朱红强调色，清爽的日间配色。'],
    'mist-night': ['雾岛·夜', '深青底色配珊瑚橙强调色。'],
    'paper': ['雪白', '纯白卡片与海蓝强调色，干净利落。'],
    'invisible': ['隐形', '去掉底板与描边，只留图标与文字，强调色为薄荷青。']
  };
  var themeCards = Array.prototype.slice.call(document.querySelectorAll('.theme-card'));
  var themeName = document.getElementById('themeName');
  var themeDesc = document.getElementById('themeDesc');
  var themeDetail = document.querySelector('.theme-detail');
  themeCards.forEach(function (card) {
    card.addEventListener('click', function () {
      var info = themeInfo[card.getAttribute('data-theme')];
      if (!info || !themeName || !themeDesc) return;
      themeCards.forEach(function (c) {
        c.setAttribute('aria-pressed', c === card ? 'true' : 'false');
      });
      themeName.textContent = info[0];
      themeDesc.textContent = info[1];
      if (themeDetail) {
        themeDetail.classList.remove('flash');
        void themeDetail.offsetWidth;
        themeDetail.classList.add('flash');
      }
    });
  });

  const tabs=[...document.querySelectorAll('[data-feature]')];
  tabs.forEach(tab=>tab.addEventListener('click',()=>{
    tabs.forEach(button=>{
      const on=tab===button;
      button.setAttribute('aria-pressed',String(on));
      document.getElementById(button.getAttribute('aria-controls')).hidden=!on;
    });
  }));
  const sections=[...links.querySelectorAll('a')];
  const highlight=()=>{
    const current=sections.filter(a=>document.querySelector(a.hash).getBoundingClientRect().top<=145).pop();
    for(const link of sections) {
      if(link===current) link.setAttribute('aria-current','location');
      else link.removeAttribute('aria-current');
    }
  };
  window.addEventListener('scroll',highlight,{passive:true});highlight();
  document.addEventListener('click',e=>{if(!nav.contains(e.target))setMenu(false)});
const desktopSwitch=document.getElementById('desktop-switch');
desktopSwitch.addEventListener('click',()=>{
 const hidden=desktopSwitch.closest('.desktop-stage').classList.toggle('cleared');
 desktopSwitch.setAttribute('aria-pressed',String(hidden));
 desktopSwitch.querySelector('span').textContent=hidden?'恢复窗口':'显示桌面';
});
const pick=document.querySelectorAll('[data-panel]'),preview=document.getElementById('islePreview');
pick.forEach(btn=>btn.addEventListener('click',()=>{
  pick.forEach(b=>b.setAttribute('aria-pressed',String(b===btn)));
  preview.src='assets/island-'+btn.dataset.panel+'.png';
  preview.alt='灵动岛'+btn.textContent+'界面预览';
}));
const sun=document.getElementById('sun');
function lightMode(light){
  document.body.classList.toggle('day',light);
  sun.setAttribute('aria-pressed',String(light));
  sun.title=light?'切换到夜景':'切换到日景';
  sun.setAttribute('aria-label',sun.title);
  document.querySelector('meta[name=theme-color]').content=light?'#f7faff':'#080f1b';
}
try{lightMode(localStorage.getItem('vine-scene')==='day')}catch{lightMode(false)}
sun.onclick=()=>{
  lightMode(!document.body.classList.contains('day'));
  try{localStorage.setItem('vine-scene',document.body.classList.contains('day')?'day':'night')}catch{}
};
document.querySelectorAll('.card .media img:not(#islePreview),.frame img').forEach(img=>{
 const settings=img.closest('.music-view');
 const open=settings?document.querySelector('.view-config'):document.createElement('button');open.type='button';if(!settings)open.className='zoom';open.setAttribute('aria-label','放大查看'+img.alt);
 if(!settings){img.replaceWith(open);open.appendChild(img);}
 open.onclick=()=>{
 const d=document.createElement('dialog');d.className='viewer';d.setAttribute('aria-label',img.alt);const x=document.createElement('button');x.textContent='关闭';x.onclick=()=>d.close();
 d.append(img.cloneNode(),x);document.body.append(d);d.onclose=()=>d.remove();d.onclick=e=>{if(e.target===d)d.close()};d.showModal()
 };
});
})();
