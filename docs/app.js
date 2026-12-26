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

  /* ---------- 滚动入场动画 ---------- */
  var reduce = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (!reduce && 'IntersectionObserver' in window) {
    var items = Array.prototype.slice.call(document.querySelectorAll(
      '.sec-head, .card, .more, .theme-grid, .theme-detail, .split, .modes, .mode-note, .release, .faq, .hero-demo'
    ));
    document.body.classList.add('anim');
    items.forEach(function (el) { el.classList.add('reveal'); });
    var io = new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (entry.isIntersecting) {
          entry.target.classList.add('in');
          io.unobserve(entry.target);
        }
      });
    }, { rootMargin: '0px 0px -6% 0px', threshold: 0.04 });
    items.forEach(function (el) { io.observe(el); });
  }

const pick=document.querySelectorAll('[data-panel]'),preview=document.getElementById('islePreview');
pick.forEach(btn=>btn.addEventListener('click',()=>{
  pick.forEach(b=>b.setAttribute('aria-pressed',String(b===btn)));
  preview.src='assets/island-'+btn.dataset.panel+'.png';
  preview.alt='灵动岛'+btn.textContent+'界面预览';
}));
const sun=document.getElementById('sun');
sun.onclick=()=>{const light=document.body.classList.toggle('day');sun.textContent=light?'夜景':'日景';sun.setAttribute('aria-pressed',light)};
document.querySelectorAll('.card .media img,.frame img').forEach(img=>{
 const open=document.createElement('button');open.type='button';open.className='zoom';open.setAttribute('aria-label','放大查看'+img.alt);
 img.replaceWith(open);open.appendChild(img);
 open.onclick=()=>{
 const d=document.createElement('dialog');d.className='viewer';const x=document.createElement('button');x.textContent='关闭';x.onclick=()=>d.close();
 d.append(img.cloneNode(),x);document.body.append(d);d.onclose=()=>d.remove();d.onclick=e=>{if(e.target===d)d.close()};d.showModal()
 };
});
})();