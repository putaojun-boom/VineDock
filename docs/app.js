(function () {
  'use strict';

  // Release metadata and links are generated atomically at build time.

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
      if (e.key === 'Escape' && links.classList.contains('open')) {
        setMenu(false);
        burger.focus();
      }
    });
  }

  /* ---------- 导航栏滚动状态 ---------- */
  var nav = document.getElementById('siteNav');
  function onScroll() {
    if (nav) nav.classList.toggle('scrolled', window.scrollY > 10);
  }
  window.addEventListener('scroll', onScroll, { passive: true });
  onScroll();

  /* ---------- 外观主题选择 + 主预览联动（H04 / H10） ---------- */
  var themeInfo = {
    'glass': ['液态玻璃', '浅色半透明卡片配海蓝强调色，桌面会从卡片下面透出来。', '「液态玻璃」主题主预览：浅色玻璃程序坞。'],
    'midnight': ['午夜玻璃', '深蓝夜色配月光蓝强调色，暗色玻璃卡片。', '「午夜玻璃」主题主预览：深蓝夜色中的暗色玻璃程序坞。'],
    'mist-day': ['雾岛·昼', '暖白底色配朱红强调色，清爽的日间配色。', '「雾岛·昼」主题主预览：暖白日间山湖与浅色程序坞。'],
    'mist-night': ['雾岛·夜', '深青底色配珊瑚橙强调色。', '「雾岛·夜」主题主预览：深青夜色下的程序坞。'],
    'paper': ['雪白', '纯白卡片与海蓝强调色，干净利落。', '「雪白」主题主预览：纯白卡片程序坞。'],
    'invisible': ['隐形', '去掉底板与描边，只留图标与文字，强调色为薄荷青。', '「隐形」主题主预览：去掉底板与描边的程序坞。']
  };
  var themeCards = Array.prototype.slice.call(document.querySelectorAll('.theme-card'));
  var themeName = document.getElementById('themeName');
  var themeDesc = document.getElementById('themeDesc');
  var themeDetail = document.querySelector('.theme-detail');
  var themePreview = document.getElementById('themePreview');
  var themePreviewImg = document.getElementById('themePreviewImg');
  var themePreviewName = document.getElementById('themePreviewName');
  var themePreviewDesc = document.getElementById('themePreviewDesc');

  function setTheme(key, push) {
    var info = themeInfo[key];
    if (!info) return false;
    themeCards.forEach(function (c) {
      c.setAttribute('aria-pressed', c.getAttribute('data-theme') === key ? 'true' : 'false');
    });
    if (themeName) themeName.textContent = info[0];
    if (themeDesc) themeDesc.textContent = info[1];
    if (themePreviewImg) {
      themePreviewImg.src = 'assets/feedback-' + key + '.png';
      themePreviewImg.alt = info[2] || (info[0] + '主题主预览');
    }
    if (themePreviewName) themePreviewName.textContent = info[0];
    if (themePreviewDesc) themePreviewDesc.textContent = info[1];
    if (themePreview) {
      themePreview.classList.remove('flash');
      void themePreview.offsetWidth;
      themePreview.classList.add('flash');
    } else if (themeDetail) {
      themeDetail.classList.remove('flash');
      void themeDetail.offsetWidth;
      themeDetail.classList.add('flash');
    }
    if (push) pushHash('#theme-' + key);
    return true;
  }

  themeCards.forEach(function (card, index) {
    card.addEventListener('click', function () {
      setTheme(card.getAttribute('data-theme'), true);
    });
    card.addEventListener('keydown', function (e) {
      if (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight' && e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
      e.preventDefault();
      var step = (e.key === 'ArrowRight' || e.key === 'ArrowDown') ? 1 : -1;
      var next = themeCards[(index + step + themeCards.length) % themeCards.length];
      next.focus();
      setTheme(next.getAttribute('data-theme'), true);
    });
  });

  /* ---------- 功能标签切换与深链（H01 / H10） ---------- */
  var tabs = [...document.querySelectorAll('[data-feature]')];
  var featureAliases = { desktop: 'desktop', island: '0', widgets: '1', menubar: '2', sort: '3', layout: '3' };
  function selectFeature(key, focusPanel) {
    let shown = null;
    tabs.forEach(function (button) {
      const on = button.getAttribute('data-feature') === key;
      button.setAttribute('aria-pressed', String(on));
      const panel = document.getElementById(button.getAttribute('aria-controls'));
      if (panel) { panel.hidden = !on; if (on) shown = panel; }
    });
    if (shown && focusPanel) {
      if (!shown.hasAttribute('tabindex')) shown.setAttribute('tabindex', '-1');
      shown.focus({ preventScroll: true });
    }
    return shown;
  }
  const featureNames = { desktop: 'desktop', '0': 'island', '1': 'widgets', '2': 'menubar', '3': 'sort' };
  function pushHash(hash) {
    if (location.hash === hash) return;
    if (history.pushState) history.pushState(null, '', hash);
    else location.hash = hash;
  }
  tabs.forEach(function (tab) {
    tab.addEventListener('click', function () {
      const key = tab.getAttribute('data-feature');
      if (selectFeature(key)) pushHash('#feature-' + featureNames[key]);
    });
  });
  // 专用体验入口（如首屏“体验回桌面”）：先选中对应演示面板，再滚动定位；通用导航（#features）不改变面板。
  function openFeatureHash(hash, push) {
    const match = /^#feature-([A-Za-z0-9-]+)$/.exec(hash || '');
    if (!match) return false;
    const raw = match[1];
    const key = featureAliases[raw] || raw;
    if (!tabs.some(function (button) { return button.getAttribute('data-feature') === key; })) return false;
    const panel = selectFeature(key, true);
    if (push) pushHash('#feature-' + raw);
    if (panel) panel.scrollIntoView({ block: 'start' });
    return true;
  }

  function routeHash(hash, push) {
    if (openFeatureHash(hash, push)) return true;
    var themeMatch = /^#theme-(glass|midnight|mist-day|mist-night|paper|invisible)$/.exec(hash || '');
    if (themeMatch) {
      setTheme(themeMatch[1], false);
      if (push && history.pushState && location.hash !== hash) history.pushState(null, '', hash);
      var themes = document.getElementById('themes');
      if (themes) themes.scrollIntoView({ block: 'start' });
      return true;
    }
    return false;
  }

  document.querySelectorAll('a[href^="#feature-"]').forEach(function (link) {
    link.addEventListener('click', function (e) {
      if (openFeatureHash(link.getAttribute('href'), true)) e.preventDefault();
    });
  });
  // History traversal with a hash emits hashchange. Handle it only once.
  window.addEventListener('hashchange', function () { routeHash(location.hash, false); });
  routeHash(location.hash, false);

  var sections = links ? [...links.querySelectorAll('a')] : [];
  var highlight = function () {
    var current = sections.filter(function (a) {
      var target = document.querySelector(a.hash);
      return target && target.getBoundingClientRect().top <= 145;
    }).pop();
    for (const link of sections) {
      if (link === current) link.setAttribute('aria-current', 'location');
      else link.removeAttribute('aria-current');
    }
  };
  window.addEventListener('scroll', highlight, { passive: true });
  highlight();
  document.addEventListener('click', function (e) { if (nav && !nav.contains(e.target)) setMenu(false); });

  /* ---------- 回桌面示例 ---------- */
  var desktopSwitch = document.getElementById('desktop-switch');
  if (desktopSwitch) {
    desktopSwitch.addEventListener('click', function () {
      const hidden = desktopSwitch.closest('.desktop-stage').classList.toggle('cleared');
      desktopSwitch.setAttribute('aria-pressed', String(hidden));
      desktopSwitch.querySelector('span').textContent = hidden ? '恢复窗口' : '显示桌面';
    });
  }

  /* ---------- 灵动岛界面预览切换 ---------- */
  var pick = document.querySelectorAll('[data-panel]'), preview = document.getElementById('islePreview');
  pick.forEach(function (btn) {
    btn.addEventListener('click', function () {
      pick.forEach(function (b) { b.setAttribute('aria-pressed', String(b === btn)); });
      preview.src = 'assets/island-' + btn.dataset.panel + '.png';
      preview.alt = '灵动岛' + btn.textContent + '界面预览';
    });
  });

  /* ---------- 日景 / 夜景（独立于软件主题） ---------- */
  var sun = document.getElementById('sun');
  function lightMode(light) {
    document.body.classList.toggle('day', light);
    if (sun) {
      sun.setAttribute('aria-pressed', String(light));
      sun.title = light ? '切换到夜景' : '切换到日景';
      sun.setAttribute('aria-label', sun.title);
    }
    var meta = document.querySelector('meta[name=theme-color]');
    if (meta) meta.content = light ? '#f7faff' : '#080f1b';
  }
  try { lightMode(localStorage.getItem('vine-scene') === 'day'); } catch (e) { lightMode(false); }
  if (sun) {
    sun.onclick = function () {
      lightMode(!document.body.classList.contains('day'));
      try { localStorage.setItem('vine-scene', document.body.classList.contains('day') ? 'day' : 'night'); } catch (e) {}
    };
  }

  /* ---------- 布局恢复演示（H05） ---------- */
  var layoutGrid = document.getElementById('layoutGrid');
  if (layoutGrid) {
    var ldIcons = [...layoutGrid.querySelectorAll('.ld-icon')];
    var ldShuffle = document.getElementById('layoutShuffle');
    var ldRestore = document.getElementById('layoutRestore');
    var ldLock = document.getElementById('layoutLock');
    var ldSave = document.getElementById('layoutSave');
    var ldStatus = document.getElementById('layoutStatus');
    var savedOrder = ldIcons.map(function (i) { return i.getAttribute('data-key'); });
    var order = savedOrder.slice();
    var locked = true;
    var setStatus = function (t) { if (ldStatus) ldStatus.textContent = t; };
    var renderLayout = function () {
      order.forEach(function (key) {
        var el = ldIcons.filter(function (i) { return i.getAttribute('data-key') === key; })[0];
        if (el) layoutGrid.appendChild(el);
      });
    };
    var setLock = function (v) {
      locked = v;
      if (ldLock) { ldLock.setAttribute('aria-pressed', String(v)); ldLock.textContent = v ? '布局锁：已锁定' : '布局锁：未锁定'; }
      if (ldSave) ldSave.disabled = v;
    };
    if (ldShuffle) ldShuffle.addEventListener('click', function () {
      var next = order.slice();
      for (var i = next.length - 1; i > 0; i--) {
        var j = Math.floor(Math.random() * (i + 1));
        var t = next[i]; next[i] = next[j]; next[j] = t;
      }
      if (next.join() === order.join()) next = next.slice(1).concat(next[0]);
      order = next;
      renderLayout();
      setStatus('已打乱图标：桌面摆放变了，自定义布局仍然保留。');
    });
    if (ldRestore) ldRestore.addEventListener('click', function () {
      order = savedOrder.slice();
      renderLayout();
      setStatus('已恢复自定义布局：8 个图标回到保存时的位置。');
    });
    if (ldLock) ldLock.addEventListener('click', function () {
      setLock(!locked);
      setStatus(locked ? '已锁定保存。仍可打乱图标或恢复原布局。' : '已解锁。保存会替换原布局。');
    });
    if (ldSave) ldSave.addEventListener('click', function () {
      if (locked) return;
      if (!window.confirm('用当前摆放替换原来的示例布局？')) {
        setStatus('已取消，原布局没有改变。');
        return;
      }
      savedOrder = order.slice();
      setLock(true);
      setStatus('已保存当前摆放为自定义布局，并重新锁定。');
    });
    setLock(true);
    renderLayout();
  }

  /* ---------- 手动游戏模式对比演示（H06） ---------- */
  var standbyToggle = document.getElementById('standbyToggle');
  var standbyStage = document.getElementById('standbyStage');
  var standbyStatus = document.getElementById('standbyStatus');
  if (standbyToggle && standbyStage) {
    standbyToggle.addEventListener('click', function () {
      var on = standbyToggle.getAttribute('aria-pressed') !== 'true';
      standbyToggle.setAttribute('aria-pressed', String(on));
      standbyToggle.textContent = on ? '恢复完整桌面' : '开启手动游戏模式';
      standbyStage.setAttribute('data-state', on ? 'on' : 'off');
      if (standbyStatus) standbyStatus.textContent = on
        ? '当前：手动游戏模式（演示）——程序坞、顶栏和灵动岛已收起，任务栏与托盘恢复入口保留。'
        : '当前：完整桌面（演示）——程序坞、顶栏和灵动岛已恢复。';
    });
  }

  /* ---------- 产品细节短演示（H11） ---------- */
  var mdStage = document.getElementById('mdStage');
  var mdCaption = document.getElementById('mdCaption');
  if (mdStage) {
    var mdTabs = [...document.querySelectorAll('[data-md]')];
    var mdText = {
      preview: '悬停预览：鼠标靠近程序坞图标时显示窗口缩略图，移开即收起。',
      layout: '恢复布局：整理后选择「恢复自定义布局」，图标回到保存时的位置。',
      progress: '灵动岛进度：支持定位的播放器可在音乐页拖动进度，时间随播放更新。'
    };
    mdTabs.forEach(function (btn) {
      btn.addEventListener('click', function () {
        var step = btn.getAttribute('data-md');
        mdTabs.forEach(function (b) { b.setAttribute('aria-pressed', String(b === btn)); });
        mdStage.setAttribute('data-step', step);
        if (mdCaption) mdCaption.textContent = mdText[step] || '';
      });
    });
  }

  /* ---------- 复制校验值（H09） ---------- */
  var copySha = document.getElementById('copySha');
  function copyText(text) {
    if (navigator.clipboard && navigator.clipboard.writeText) return navigator.clipboard.writeText(text);
    return new Promise(function (resolve, reject) {
      var ta = document.createElement('textarea');
      ta.value = text;
      ta.setAttribute('readonly', '');
      ta.style.position = 'fixed';
      ta.style.opacity = '0';
      document.body.appendChild(ta);
      ta.select();
      try { document.execCommand('copy'); resolve(); } catch (err) { reject(err); } finally { ta.remove(); }
    });
  }
  if (copySha) {
    copySha.addEventListener('click', function () {
      var code = document.getElementById('sha256Value');
      var text = String((code && (code.getAttribute('data-sha') || code.textContent)) || '').trim().toUpperCase();
      if (!text) return;
      copyText(text).then(function () {
        copySha.textContent = '已复制校验值';
        setTimeout(function () { copySha.textContent = '复制校验值'; }, 1800);
      }, function () {
        copySha.textContent = '复制失败，请手动选择上方文本';
      });
    });
  }

  /* ---------- 图片放大预览 ---------- */
  document.querySelectorAll('.card .media img:not(#islePreview),.frame img').forEach(function (img) {
    const settings = img.closest('.music-view');
    const open = settings ? document.querySelector('.view-config') : document.createElement('button');
    open.type = 'button';
    if (!settings) open.className = 'zoom';
    open.setAttribute('aria-label', '放大查看' + img.alt);
    if (!settings) { img.replaceWith(open); open.appendChild(img); }
    open.onclick = function () {
      const d = document.createElement('dialog');
      d.className = 'viewer';
      d.setAttribute('aria-label', img.alt);
      const x = document.createElement('button');
      x.textContent = '关闭';
      x.onclick = function () { d.close(); };
      d.append(img.cloneNode(), x);
      document.body.append(d);
      d.onclose = function () { d.remove(); };
      d.onclick = function (e) { if (e.target === d) d.close(); };
      d.showModal();
    };
  });
})();
;// The walkthrough uses fixed sample text and never reads the desktop.
(function(){
 const panel=document.querySelector('.walk');
 if(!panel)return;
 const controls=panel.querySelector('.walk-actions');
 const buttons=controls.querySelectorAll('[data-step]');
 const note=document.getElementById('walkStatus');
 controls.hidden=false;
 buttons.forEach(function(button){
   button.addEventListener('click',function(){
     panel.dataset.stage=button.dataset.step;
     buttons.forEach(function(other){other.setAttribute('aria-pressed',String(other===button))});
     note.textContent=['前文 · 拍摄地点','起点 · 集合时间','后文 · 携带物品'][Number(button.dataset.step)];
   });
 });
})();
