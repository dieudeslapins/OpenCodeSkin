namespace OpenCodeSkin.Core;

/// <summary>
/// Ajoute des favoris aux sessions et aux projets d'OpenCode : une étoile sur
/// chaque session (liste de l'accueil et en-tête de conversation) et un onglet
/// « Favoris » en haut de l'accueil. Les favoris sont enregistrés dans le
/// localStorage du renderer ; le script est idempotent et se réapplique après
/// chaque rendu de l'interface.
/// </summary>
public static class Favorites
{
    public const string Key = "favorites-v2";

    public const string Script = """
(() => {
  const KEY = 'favorites-v2';
  const STORE = 'ocx.favorites.v1';
  const TABKEY = 'ocx.favorites.tab';
  const STYLE_ID = 'ocx-fav-style';
  const prev = window.__ocxFavorites;
  if (prev && prev.key === KEY) { try { prev.ensure(); } catch (e) {} return 'cached'; }
  if (prev && prev.dispose) { try { prev.dispose(); } catch (e) {} }
  window.__ocxFavorites = null;

  const head = document.head || document.documentElement;
  if (!document.getElementById(STYLE_ID)) {
    const style = document.createElement('style');
    style.id = STYLE_ID;
    style.textContent = `
      .ocx-star {
        display: inline-flex; align-items: center; justify-content: center;
        width: 22px; height: 22px; padding: 0; border: 0; border-radius: 6px;
        background: transparent; cursor: pointer; color: var(--v2-text-text-faint, #8b8b93);
        transition: color 120ms ease, background-color 120ms ease, opacity 120ms ease;
      }
      .ocx-star:hover { color: var(--v2-text-text-base, #e7e7ea); background: var(--v2-overlay-simple-overlay-hover, rgba(127,127,127,.14)); }
      .ocx-star svg { display: block; fill: none; stroke: currentColor; stroke-width: 1.35; stroke-linejoin: round; }
      .ocx-star[data-on] { color: #f2c14e; }
      .ocx-star[data-on] svg { fill: currentColor; }
      .ocx-star[data-on]:hover { color: #f6cf6d; }
      .ocx-star-row { position: absolute; right: 5px; top: 50%; transform: translateY(-50%); opacity: 0; z-index: 2; }
      [data-component="home-session-row-container"]:hover .ocx-star-row,
      .ocx-star-row[data-on] { opacity: 1; }
      .ocx-star-ghost { width: 20px; height: 20px; }
      .ocx-star-header { margin-inline-end: 2px; }
      [data-ocx-pin-label] {
        padding: 2px 6px 1px; margin-bottom: 2px; font-size: 10.5px; letter-spacing: .04em;
        text-transform: uppercase; font-weight: 540; color: var(--v2-text-text-faint, #8b8b93);
      }
      [data-ocx-tabs] { display: flex; gap: 2px; margin-top: 8px; padding-bottom: 2px; }
      [data-ocx-tab] {
        display: inline-flex; align-items: center; gap: 5px; height: 26px; padding: 0 9px;
        border: 0; border-radius: 6px; background: transparent; cursor: pointer;
        font-size: 12px; font-weight: 530; color: var(--v2-text-text-muted, #a1a1aa);
        transition: background-color 120ms ease, color 120ms ease;
      }
      [data-ocx-tab]:hover { background: var(--v2-background-bg-layer-02, rgba(127,127,127,.1)); color: var(--v2-text-text-base, #e7e7ea); }
      [data-ocx-tab][data-active] { background: var(--v2-background-bg-layer-03, rgba(127,127,127,.16)); color: var(--v2-text-text-base, #e7e7ea); }
      [data-ocx-tab] svg { display: block; fill: none; stroke: currentColor; stroke-width: 1.4; }
      [data-ocx-tab][data-active] svg { fill: #f2c14e; stroke: #f2c14e; }
      [data-ocx-count] { min-width: 15px; font-size: 10.5px; color: var(--v2-text-text-faint, #8b8b93); }
      [data-ocx-count]:empty { display: none; }
      [data-ocx-favs] { padding: 4px 12px 40px 0; }
      [data-ocx-fav-group] + [data-ocx-fav-group] { margin-top: 14px; }
      [data-ocx-fav-project] { display: flex; align-items: center; gap: 7px; padding: 4px 6px; }
      [data-ocx-fav-avatar] {
        display: inline-flex; align-items: center; justify-content: center; width: 16px; height: 16px;
        border-radius: 4px; background: var(--v2-background-bg-layer-03, rgba(127,127,127,.16));
        font-size: 9.5px; font-weight: 600; color: var(--v2-text-text-muted, #a1a1aa); text-transform: uppercase;
      }
      [data-ocx-fav-project-name] { font-size: 11.5px; font-weight: 540; color: var(--v2-text-text-muted, #a1a1aa); }
      [data-ocx-fav-row] { display: flex; align-items: center; gap: 4px; border-radius: 6px; padding-right: 4px; }
      [data-ocx-fav-row]:hover { background: var(--v2-overlay-simple-overlay-hover, rgba(127,127,127,.14)); }
      [data-ocx-fav-link] {
        display: flex; align-items: baseline; gap: 8px; flex: 1; min-width: 0; padding: 7px 6px;
        border-radius: 6px; text-decoration: none; color: var(--v2-text-text-muted, #a1a1aa);
      }
      [data-ocx-fav-link]:hover { color: var(--v2-text-text-base, #e7e7ea); }
      [data-ocx-fav-title] { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 13px; font-weight: 500; }
      [data-ocx-fav-meta] { flex-shrink: 0; font-size: 10.5px; color: var(--v2-text-text-faint, #8b8b93); }
      [data-ocx-fav-empty] { padding: 20px 8px; text-align: center; color: var(--v2-text-text-faint, #8b8b93); font-size: 12.5px; }
      [data-ocx-fav-empty-title] { margin-bottom: 4px; font-size: 13px; font-weight: 540; color: var(--v2-text-text-muted, #a1a1aa); }
    `;
    head.appendChild(style);
  }

  const emptyStore = () => ({ sessions: {}, projects: {}, server: '' });
  const read = () => {
    try {
      const v = JSON.parse(localStorage.getItem(STORE) || 'null');
      if (!v || typeof v !== 'object') return emptyStore();
      return {
        sessions: v.sessions && typeof v.sessions === 'object' ? v.sessions : {},
        projects: v.projects && typeof v.projects === 'object' ? v.projects : {},
        server: typeof v.server === 'string' ? v.server : ''
      };
    } catch (e) { return emptyStore(); }
  };
  const write = (state) => { try { localStorage.setItem(STORE, JSON.stringify(state)); } catch (e) {} };

  let serverMemo = read().server;
  let mode = 'recent';
  try { if (localStorage.getItem(TABKEY) === 'favorites') mode = 'favorites'; } catch (e) {}
  let favSig = '';
  let timer = 0;

  const esc = (v) => String(v == null ? '' : v).replace(/[&<>"']/g, (c) => (
    { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const cssEsc = (v) => (window.CSS && CSS.escape ? CSS.escape(String(v)) : String(v).replace(/["\\]/g, '\\$&'));

  const activeTab = () => document.querySelector('[data-titlebar-tab][data-active="true"] a[data-slot="tab-link"]');
  const tabLinks = () => Array.prototype.slice.call(document.querySelectorAll('a[data-slot="tab-link"]'));
  const serverOf = (href) => { const m = /\/server\/([^/]+)\//.exec(href || ''); return m ? m[1] : ''; };
  const sessionIdOf = (href) => { const m = /\/session\/([^/?#]+)/.exec(href || ''); return m ? m[1] : ''; };
  const currentSession = () => { const a = activeTab(); return a ? sessionIdOf(a.getAttribute('href')) : ''; };
  const currentServer = () => {
    const a = activeTab();
    let s = a ? serverOf(a.getAttribute('href')) : '';
    if (!s) { for (const t of tabLinks()) { s = serverOf(t.getAttribute('href')); if (s) break; } }
    if (!s) s = serverMemo;
    if (s && s !== serverMemo) {
      serverMemo = s;
      const st = read();
      if (st.server !== s) { st.server = s; write(st); }
    }
    return s;
  };

  const homeRow = (id) => {
    try { return document.querySelector('[data-component="home-session-row-container"][data-session-id="' + cssEsc(id) + '"]'); }
    catch (e) { return null; }
  };
  const labelsOf = (row) => {
    const box = row ? row.querySelector('[data-slot="home-session-labels"]') : null;
    const title = box && box.children[0] ? (box.children[0].textContent || '').trim() : '';
    let project = '';
    const second = box && box.children[1] ? box.children[1] : null;
    if (second) {
      const source = second.querySelector('span') || second;
      project = (source.textContent || '').trim();
    }
    if (!project) {
      const selected = document.querySelector('button[data-component="home-project-row"][data-selected] [data-slot="home-row-label"]');
      if (selected) project = (selected.textContent || '').trim();
    }
    return { title: title, project: project };
  };
  const tabTitleOf = (id) => {
    const tab = tabLinks().filter((a) => sessionIdOf(a.getAttribute('href')) === id)[0];
    if (!tab) return '';
    const host = tab.closest('[data-titlebar-tab]');
    if (host && host.getAttribute('data-editing') === 'true') return '';
    const t = tab.querySelector('[data-slot="tab-title"]');
    return t ? (t.textContent || '').trim() : '';
  };
  const liveMeta = (id) => {
    const fromRow = labelsOf(homeRow(id));
    let title = tabTitleOf(id) || fromRow.title;
    let project = fromRow.project;
    if (!project && id === currentSession()) {
      const p = document.querySelector('[data-slot="session-location-project"]');
      if (p) project = (p.textContent || '').trim();
    }
    return { title: title, project: project };
  };
  const metaFor = (id) => {
    const st = read();
    const saved = st.sessions[id] || {};
    const live = liveMeta(id);
    const title = live.title || saved.title;
    const project = live.project || saved.project;
    const server = currentServer() || saved.server;
    return { title: title || id, project: project || 'Sessions', server: server };
  };

  const syncFavoritesMeta = () => {
    const st = read();
    const ids = Object.keys(st.sessions);
    if (!ids.length) return;
    const server = currentServer();
    let changed = false;
    for (const id of ids) {
      const item = st.sessions[id];
      if (!item) continue;
      const live = liveMeta(id);
      if (live.title && live.title !== item.title) { item.title = live.title; changed = true; }
      if (live.project && live.project !== item.project) { item.project = live.project; changed = true; }
      if (server && !item.server) { item.server = server; changed = true; }
    }
    if (changed) write(st);
  };

  const isFav = (kind, id) => {
    const st = read();
    return kind === 'project' ? !!st.projects[id] : !!st.sessions[id];
  };

  const STAR_PATH = 'M8 1.6l2 3.95 4.36.64-3.16 3.08.75 4.34L8 11.56l-3.95 2.05.75-4.34L1.64 6.19 6 5.55z';
  const syncStar = (b, on) => {
    if (on) b.setAttribute('data-on', ''); else b.removeAttribute('data-on');
    b.setAttribute('aria-pressed', on ? 'true' : 'false');
    b.setAttribute('aria-label', on ? 'Retirer des favoris' : 'Ajouter aux favoris');
    b.setAttribute('title', on ? 'Retirer des favoris' : 'Ajouter aux favoris');
  };
  const starButton = (kind, id, on) => {
    const b = document.createElement('button');
    b.type = 'button';
    b.className = 'ocx-star';
    b.setAttribute('data-ocx-star', '');
    b.setAttribute('data-kind', kind);
    b.setAttribute('data-id', id);
    b.innerHTML = '<svg viewBox="0 0 16 16" width="14" height="14" aria-hidden="true" focusable="false"><path d="' + STAR_PATH + '"></path></svg>';
    syncStar(b, on);
    return b;
  };
  const syncAllStars = () => {
    for (const b of document.querySelectorAll('[data-ocx-star]')) {
      syncStar(b, isFav(b.getAttribute('data-kind') || 'session', b.getAttribute('data-id') || ''));
    }
  };

  const decorateSessionRows = () => {
    for (const row of document.querySelectorAll('[data-component="home-session-row-container"][data-session-id]')) {
      const id = row.getAttribute('data-session-id') || '';
      if (!id) continue;
      const btn = row.querySelector('button[data-component="home-session-row"]');
      if (btn && btn.style.paddingRight !== '2.1rem') btn.style.paddingRight = '2.1rem';
      let star = row.querySelector(':scope > [data-ocx-star-row]');
      if (!star) {
        star = starButton('session', id, isFav('session', id));
        star.setAttribute('data-ocx-star-row', '');
        star.classList.add('ocx-star-row');
        row.appendChild(star);
      } else if (star.getAttribute('data-id') !== id) {
        star.setAttribute('data-id', id);
        syncStar(star, isFav('session', id));
      }
    }
  };

  const decorateProjects = () => {
    const containers = [];
    for (const btn of document.querySelectorAll('button[data-component="home-project-row"]')) {
      const row = btn.parentElement;
      if (!row) continue;
      const label = btn.querySelector('[data-slot="home-row-label"]');
      const name = label ? (label.textContent || '').trim() : '';
      if (!name) continue;
      const actions = row.querySelector('[data-slot="home-row-actions"]');
      if (actions && !actions.querySelector('[data-ocx-star]')) {
        const star = starButton('project', name, isFav('project', name));
        star.classList.add('ocx-star-ghost');
        actions.insertBefore(star, actions.firstChild);
      }
      if (isFav('project', name)) {
        row.style.order = '-1';
        row.setAttribute('data-ocx-pin', '');
      } else {
        row.style.removeProperty('order');
        row.removeAttribute('data-ocx-pin');
      }
      if (row.parentElement && containers.indexOf(row.parentElement) < 0) containers.push(row.parentElement);
    }
    for (const list of containers) {
      const pinned = list.querySelectorAll(':scope > [data-ocx-pin]').length;
      const label = list.querySelector(':scope > [data-ocx-pin-label]');
      if (pinned && !label) {
        const marker = document.createElement('div');
        marker.setAttribute('data-ocx-pin-label', '');
        marker.textContent = 'Favoris';
        marker.style.order = '-2';
        list.appendChild(marker);
      } else if (!pinned && label) {
        label.remove();
      }
    }
  };

  const decorateHeader = () => {
    const actions = document.querySelector('.session-header-actions');
    if (!actions) return;
    const id = currentSession();
    if (!id) return;
    let star = actions.querySelector(':scope > [data-ocx-star]');
    if (!star) {
      star = starButton('session', id, isFav('session', id));
      star.classList.add('ocx-star-header');
      const triggers = actions.querySelectorAll(':scope > [data-component="tooltip-v2-trigger"]');
      const anchor = triggers.length ? triggers[triggers.length - 1] : actions.lastElementChild;
      actions.insertBefore(star, anchor || null);
    } else if (star.getAttribute('data-id') !== id) {
      star.setAttribute('data-id', id);
      syncStar(star, isFav('session', id));
    }
  };

  const homeSection = () => {
    const list = document.querySelector('[data-slot="home-sessions-list"]');
    return list ? list.closest('section') : null;
  };

  const ensureTabs = () => {
    const section = homeSection();
    if (!section) return;
    const search = section.querySelector('[data-component="home-session-search"]');
    const host = search && search.parentElement ? search.parentElement : section;
    let tabs = host.querySelector(':scope > [data-ocx-tabs]');
    if (!tabs) {
      tabs = document.createElement('div');
      tabs.setAttribute('data-ocx-tabs', '');
      tabs.innerHTML =
        '<button type="button" data-ocx-tab="recent">R\u00e9cents</button>' +
        '<button type="button" data-ocx-tab="favorites">' +
          '<svg viewBox="0 0 16 16" width="12" height="12" aria-hidden="true"><path d="' + STAR_PATH + '"></path></svg>' +
          '<span>Favoris</span><span data-ocx-count></span>' +
        '</button>';
      if (search && search.nextSibling) host.insertBefore(tabs, search.nextSibling);
      else if (search) host.appendChild(tabs);
      else host.insertBefore(tabs, host.firstChild);
    }
    for (const tab of tabs.querySelectorAll('[data-ocx-tab]')) {
      if (tab.getAttribute('data-ocx-tab') === mode) tab.setAttribute('data-active', '');
      else tab.removeAttribute('data-active');
    }
  };

  const ago = (at) => {
    if (!at) return '';
    const diff = Date.now() - at;
    if (diff < 60000) return '\u00e0 l\u2019instant';
    const min = Math.round(diff / 60000);
    if (min < 60) return 'il y a ' + min + ' min';
    const h = Math.round(min / 60);
    if (h < 24) return 'il y a ' + h + ' h';
    const d = Math.round(h / 24);
    if (d < 30) return 'il y a ' + d + ' j';
    const mo = Math.round(d / 30);
    return 'il y a ' + mo + ' mois';
  };

  const renderFavorites = (force) => {
    const section = homeSection();
    if (!section) return;
    const st = read();
    const items = Object.keys(st.sessions).map((id) => Object.assign({ id: id }, st.sessions[id]));
    items.sort((a, b) => (b.at || 0) - (a.at || 0));
    const groups = [];
    const index = {};
    for (const item of items) {
      const key = String(item.project || 'Sessions').trim() || 'Sessions';
      if (!index[key]) { index[key] = { name: key, list: [] }; groups.push(index[key]); }
      index[key].list.push(item);
    }
    const sig = mode + '|' + groups.map((g) => g.name + ':' + g.list.map((x) => x.id + '=' + (x.title || '')).join(',')).join(';');
    let box = section.querySelector(':scope > [data-ocx-favs]');
    if (!force && sig === favSig && box) return;
    favSig = sig;
    if (!box) {
      box = document.createElement('div');
      box.setAttribute('data-ocx-favs', '');
      section.appendChild(box);
    }
    const fallbackServer = currentServer();
    let html = '';
    if (!groups.length) {
      html += '<div data-ocx-fav-empty><div data-ocx-fav-empty-title>Aucun favori</div>' +
              '<div>Survolez une session et cliquez sur l\u2019\u00e9toile pour la retrouver ici.</div></div>';
    }
    for (const group of groups) {
      const letter = (group.name.trim()[0] || '?').toUpperCase();
      html += '<div data-ocx-fav-group><div data-ocx-fav-project>' +
              '<span data-ocx-fav-avatar>' + esc(letter) + '</span>' +
              '<span data-ocx-fav-project-name>' + esc(group.name) + '</span></div>';
      for (const item of group.list) {
        const server = item.server || fallbackServer;
        const title = item.title || item.id;
        const star = '<button type="button" class="ocx-star" data-ocx-star data-kind="session" data-id="' + esc(item.id) + '"' +
                     ' data-on aria-label="Retirer des favoris" title="Retirer des favoris">' +
                     '<svg viewBox="0 0 16 16" width="14" height="14" aria-hidden="true" focusable="false"><path d="' + STAR_PATH + '"></path></svg></button>';
        if (server) {
          html += '<div data-ocx-fav-row><a data-ocx-fav-link href="/server/' + esc(server) + '/session/' + esc(item.id) + '">' +
                  '<span data-ocx-fav-title>' + esc(title) + '</span>' +
                  '<span data-ocx-fav-meta>' + esc(ago(item.at)) + '</span></a>' + star + '</div>';
        } else {
          html += '<div data-ocx-fav-row><span data-ocx-fav-link><span data-ocx-fav-title>' + esc(title) + '</span>' +
                  '<span data-ocx-fav-meta>' + esc(ago(item.at)) + '</span></span>' + star + '</div>';
        }
      }
      html += '</div>';
    }
    box.innerHTML = html;
  };

  const applyMode = () => {
    const section = homeSection();
    if (!section) return;
    const favMode = mode === 'favorites';
    const list = section.querySelector('[data-slot="home-sessions-list"]');
    const search = section.querySelector('[data-component="home-session-search"]');
    const newBtn = section.querySelector('[data-action="home-new-session"]');
    const newWrap = newBtn ? newBtn.parentElement : null;
    const box = section.querySelector(':scope > [data-ocx-favs]');
    if (list) list.style.display = favMode ? 'none' : '';
    if (search) search.style.display = favMode ? 'none' : '';
    if (newWrap) newWrap.style.display = favMode ? 'none' : '';
    if (box) box.style.display = favMode ? '' : 'none';
    for (const tab of section.querySelectorAll('[data-ocx-tab]')) {
      if (tab.getAttribute('data-ocx-tab') === mode) tab.setAttribute('data-active', '');
      else tab.removeAttribute('data-active');
    }
    const count = section.querySelector('[data-ocx-count]');
    const total = Object.keys(read().sessions).length;
    if (count) count.textContent = total > 0 ? String(total) : '';
  };

  const setMode = (next) => {
    mode = next === 'favorites' ? 'favorites' : 'recent';
    try { localStorage.setItem(TABKEY, mode); } catch (e) {}
    ensureTabs();
    renderFavorites(true);
    applyMode();
  };

  const toggle = (kind, id) => {
    if (!id) return;
    const st = read();
    if (kind === 'project') {
      if (st.projects[id]) delete st.projects[id];
      else st.projects[id] = { at: Date.now() };
    } else {
      if (st.sessions[id]) delete st.sessions[id];
      else {
        const meta = metaFor(id);
        st.sessions[id] = { title: meta.title, project: meta.project, server: meta.server, at: Date.now() };
      }
    }
    write(st);
    decorateProjects();
    decorateSessionRows();
    decorateHeader();
    renderFavorites(true);
    syncAllStars();
    applyMode();
  };

  const onClick = (event) => {
    const target = event.target;
    if (!target || !target.closest) return;
    const star = target.closest('[data-ocx-star]');
    if (star) {
      event.preventDefault();
      event.stopPropagation();
      toggle(star.getAttribute('data-kind') || 'session', star.getAttribute('data-id') || '');
      return;
    }
    const tab = target.closest('[data-ocx-tab]');
    if (tab) {
      event.preventDefault();
      event.stopPropagation();
      setMode(tab.getAttribute('data-ocx-tab'));
    }
  };
  const onDown = (event) => {
    const target = event.target;
    if (target && target.closest && target.closest('[data-ocx-star]')) event.stopPropagation();
  };

  const decorate = () => {
    try { syncFavoritesMeta(); } catch (e) {}
    try { decorateSessionRows(); } catch (e) {}
    try { decorateProjects(); } catch (e) {}
    try { decorateHeader(); } catch (e) {}
    try { ensureTabs(); } catch (e) {}
    try { renderFavorites(); } catch (e) {}
    try { applyMode(); } catch (e) {}
  };
  const schedule = () => {
    if (timer) return;
    timer = setTimeout(() => { timer = 0; try { decorate(); } catch (e) {} }, 120);
  };

  const observer = new MutationObserver(() => schedule());
  try {
    observer.observe(document.body || document.documentElement, { childList: true, subtree: true });
  } catch (e) {}
  const titleTimer = setInterval(() => {
    try { syncFavoritesMeta(); } catch (e) {}
    try { renderFavorites(); } catch (e) {}
  }, 1000);

  document.addEventListener('click', onClick, true);
  document.addEventListener('pointerdown', onDown, true);

  window.__ocxFavorites = {
    key: KEY,
    ensure: schedule,
    dispose: () => {
      try { observer.disconnect(); } catch (e) {}
      document.removeEventListener('click', onClick, true);
      document.removeEventListener('pointerdown', onDown, true);
      if (timer) clearTimeout(timer);
      clearInterval(titleTimer);
      for (const el of document.querySelectorAll('[data-ocx-star], [data-ocx-tabs], [data-ocx-favs], [data-ocx-pin-label]')) {
        el.remove();
      }
      for (const el of document.querySelectorAll('[data-component="home-session-row"]')) {
        el.style.removeProperty('padding-right');
      }
      for (const el of document.querySelectorAll('[data-ocx-pin]')) el.removeAttribute('data-ocx-pin');
      for (const el of document.querySelectorAll('[style*="order"]')) el.style.removeProperty('order');
      const search = document.querySelector('[data-component="home-session-search"]');
      const list = document.querySelector('[data-slot="home-sessions-list"]');
      const newBtn = document.querySelector('[data-action="home-new-session"]');
      if (search) search.style.removeProperty('display');
      if (list) list.style.removeProperty('display');
      if (newBtn && newBtn.parentElement) newBtn.parentElement.style.removeProperty('display');
      const style = document.getElementById(STYLE_ID);
      if (style) style.remove();
    }
  };

  decorate();
  return 'ok';
})()
""";
}
