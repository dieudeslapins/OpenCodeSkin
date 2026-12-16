namespace OpenCodeSkin.Core;

/// <summary>Page mobile autonome servie par <see cref="RemoteServer"/> (en français).</summary>
public static class RemotePage
{
    public const string Html = """
<!doctype html>
<html lang="fr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
<meta name="theme-color" content="#0b0c12">
<meta name="apple-mobile-web-app-capable" content="yes">
<title>OpenCode Skin · Télécommande</title>
<style>
:root{--bg:#0b0c12;--card:#141722;--card2:#1b2030;--line:#252a3b;--text:#e7e9f3;--muted:#8b90a6;--accent:#7aa2f7;--accent2:#4f7fe0;--green:#4ec97a;--amber:#e6a73c;--red:#e05d5d;}
*{box-sizing:border-box;-webkit-tap-highlight-color:transparent;}
html,body{height:100%;margin:0;}
body{background:var(--bg);color:var(--text);font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,sans-serif;font-size:15px;line-height:1.4;overscroll-behavior:none;}
button,textarea,input{font:inherit;color:inherit;}
button{cursor:pointer;border:0;background:none;}
.hidden{display:none !important;}
.screen{min-height:100dvh;}
/* ---- login ---- */
#login{display:flex;align-items:center;justify-content:center;padding:24px;}
.login-card{width:100%;max-width:360px;background:var(--card);border:1px solid var(--line);border-radius:18px;padding:28px 22px;text-align:center;}
.logo{width:52px;height:52px;border-radius:14px;background:var(--accent);color:#0b0d12;display:flex;align-items:center;justify-content:center;font-size:24px;margin:0 auto 14px;}
.login-card h1{margin:0;font-size:20px;}
.sub{margin:4px 0 20px;color:var(--muted);font-size:13px;}
#pin{width:100%;padding:14px;border-radius:12px;border:1px solid var(--line);background:#0d0f17;text-align:center;font-size:24px;letter-spacing:8px;outline:none;}
#pin:focus{border-color:var(--accent);}
#login-btn{width:100%;margin-top:12px;padding:13px;border-radius:12px;background:var(--accent);color:#0b0d12;font-weight:600;font-size:16px;}
#login-btn:disabled{opacity:.6;}
.err{color:var(--red);font-size:13px;min-height:18px;margin:12px 0 0;}
.hint{color:var(--muted);font-size:12px;margin:10px 0 0;}
/* ---- app ---- */
#app{display:flex;flex-direction:column;height:100dvh;}
header{display:flex;align-items:center;justify-content:space-between;padding:10px 14px;padding-top:calc(10px + env(safe-area-inset-top));background:#0f1118;border-bottom:1px solid var(--line);flex-shrink:0;}
.brand{display:flex;align-items:center;gap:8px;font-weight:600;font-size:14px;}
.dot{width:8px;height:8px;border-radius:50%;background:var(--muted);display:inline-block;}
.dot.ok{background:var(--green);}
.dot.warn{background:var(--amber);}
.ghost{padding:6px 10px;border-radius:8px;border:1px solid var(--line);color:var(--muted);font-size:12px;background:transparent;}
.ghost.small{font-size:11px;padding:3px 8px;}
#main{flex:1;overflow-y:auto;padding:10px 10px 16px;display:flex;flex-direction:column;gap:10px;-webkit-overflow-scrolling:touch;}
.card{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:10px 12px;}
.card-head{display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:6px;font-size:12px;font-weight:600;letter-spacing:.03em;color:var(--muted);text-transform:uppercase;}
.pill{font-size:11px;font-weight:600;padding:2px 8px;border-radius:99px;background:var(--card2);color:var(--muted);text-transform:none;letter-spacing:0;}
.pill.busy{color:#0b0d12;background:var(--amber);}
.pill.ready{color:var(--green);background:rgba(78,201,122,.14);}
/* sessions */
#sessions{display:flex;flex-direction:column;gap:4px;}
.sess{display:flex;align-items:center;gap:6px;border-radius:10px;padding:2px 4px;}
.sess.active{background:rgba(122,162,247,.12);}
.chk{display:flex;align-items:center;justify-content:center;padding:8px 4px;flex-shrink:0;}
.chk input{width:20px;height:20px;accent-color:var(--accent);}
.sess-main{flex:1;display:flex;align-items:center;justify-content:space-between;gap:8px;padding:9px 6px;text-align:left;min-width:0;}
.sess-title{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:14px;}
.sess.active .sess-title{font-weight:600;color:var(--accent);}
.sess-state{font-size:11px;color:var(--muted);flex-shrink:0;}
.sess-state.busy{color:var(--amber);}
/* conversation */
#messages{display:flex;flex-direction:column;gap:8px;}
.msg{padding:9px 11px;border-radius:12px;white-space:pre-wrap;word-break:break-word;font-size:14px;max-width:100%;}
.msg.assistant{background:var(--card2);align-self:flex-start;border-bottom-left-radius:4px;}
.msg.user{background:var(--accent2);color:#fff;align-self:flex-end;border-bottom-right-radius:4px;max-width:88%;}
.msg.notice{align-self:center;background:transparent;color:var(--muted);font-size:12px;text-align:center;padding:2px 8px;}
.empty{color:var(--muted);font-size:13px;text-align:center;padding:12px 0;}
/* question */
.qcard{border-color:rgba(230,167,60,.5);background:#181521;}
.qtext{font-size:15px;font-weight:600;white-space:pre-wrap;margin-bottom:4px;}
.qhint{font-size:12px;color:var(--muted);white-space:pre-wrap;margin-bottom:8px;}
.qoptions{display:flex;flex-direction:column;gap:6px;margin-bottom:8px;}
.qopt{display:flex;align-items:center;gap:10px;width:100%;text-align:left;padding:11px 12px;border-radius:10px;border:1px solid var(--line);background:#111420;font-size:14px;}
.qopt.picked{border-color:var(--accent);background:rgba(122,162,247,.18);}
.qopt:disabled{opacity:.5;}
.qbox{width:18px;height:18px;border-radius:50%;border:1.5px solid var(--muted);flex-shrink:0;display:flex;align-items:center;justify-content:center;font-size:11px;}
.qbox.multi{border-radius:5px;}
.qopt.picked .qbox{border-color:var(--accent);background:var(--accent);color:#0b0d12;}
.qkey{margin-left:auto;font-size:11px;color:var(--muted);border:1px solid var(--line);border-radius:5px;padding:0 5px;flex-shrink:0;}
.qcustom input{width:100%;padding:11px 12px;border-radius:10px;border:1px solid var(--line);background:#0d0f17;font-size:16px;outline:none;margin-bottom:8px;}
.qcustom input:focus{border-color:var(--accent);}
.qactions{display:flex;justify-content:flex-end;}
/* composer */
#composer{flex-shrink:0;background:#0f1118;border-top:1px solid var(--line);padding:8px 10px;padding-bottom:calc(8px + env(safe-area-inset-bottom));}
.send-target{display:flex;align-items:center;justify-content:space-between;gap:8px;font-size:11.5px;color:var(--muted);margin-bottom:6px;}
.composer-row{display:flex;align-items:flex-end;gap:8px;}
#text{flex:1;resize:none;min-height:42px;max-height:140px;padding:10px 12px;border-radius:12px;border:1px solid var(--line);background:#0d0f17;font-size:16px;outline:none;line-height:1.35;}
#text:focus{border-color:var(--accent);}
.actions{display:flex;flex-direction:column;gap:6px;}
.primary{padding:10px 14px;border-radius:12px;background:var(--accent);color:#0b0d12;font-weight:600;font-size:14px;white-space:nowrap;}
.primary:disabled{opacity:.45;}
.danger{padding:10px 12px;border-radius:12px;background:rgba(224,93,93,.16);color:#ff9b9b;font-weight:600;font-size:13px;border:1px solid rgba(224,93,93,.4);white-space:nowrap;}
#toast{position:fixed;left:50%;bottom:calc(86px + env(safe-area-inset-bottom));transform:translateX(-50%);max-width:88vw;background:#232838;border:1px solid var(--line);color:var(--text);padding:9px 14px;border-radius:10px;font-size:13px;box-shadow:0 6px 24px rgba(0,0,0,.45);z-index:50;text-align:center;}
</style>
</head>
<body>

<div id="login" class="screen">
  <div class="login-card">
    <div class="logo">◆</div>
    <h1>OpenCode Skin</h1>
    <div class="sub">Télécommande locale</div>
    <form id="login-form">
      <input id="pin" type="password" inputmode="numeric" pattern="[0-9]*" maxlength="6" autocomplete="off" placeholder="••••••" aria-label="Code PIN">
      <button id="login-btn" type="submit">Se connecter</button>
    </form>
    <div id="login-err" class="err"></div>
    <div class="hint">Saisis le code PIN affiché dans les réglages d'OpenCode Skin sur le PC. Le téléphone doit être sur le même réseau local.</div>
  </div>
</div>

<div id="app" class="screen hidden">
  <header>
    <div class="brand"><span id="conn-dot" class="dot"></span> OpenCode Skin</div>
    <button id="logout" class="ghost">Verrouiller</button>
  </header>
  <main id="main">
    <section class="card">
      <div class="card-head"><span>Sessions</span></div>
      <div id="sessions"></div>
    </section>
    <section class="card">
      <div class="card-head">
        <span id="conv-title">Conversation</span>
        <span id="conv-status" class="pill"></span>
      </div>
      <div id="messages"></div>
    </section>
    <section id="question-card" class="card qcard hidden">
      <div class="card-head">
        <span id="q-title">Question</span>
        <span id="q-progress" class="pill hidden"></span>
      </div>
      <div id="q-text" class="qtext"></div>
      <div id="q-hint" class="qhint"></div>
      <div id="q-options" class="qoptions"></div>
      <div id="q-custom-wrap" class="qcustom hidden">
        <input id="q-custom" type="text" placeholder="Votre réponse…" autocomplete="off">
      </div>
      <div class="qactions">
        <button id="q-advance" class="primary">Valider</button>
      </div>
    </section>
  </main>
  <footer id="composer">
    <div class="send-target">
      <span id="send-target-label">Envoi vers la session active</span>
      <button id="clear-sel" class="ghost small hidden">Effacer la sélection</button>
    </div>
    <div class="composer-row">
      <textarea id="text" rows="1" placeholder="Écrire une demande…"></textarea>
      <div class="actions">
        <button id="send-btn" class="primary">Envoyer</button>
        <button id="stop-btn" class="danger hidden">Arrêter</button>
      </div>
    </div>
  </footer>
</div>

<div id="toast" class="hidden"></div>

<script>
(() => {
  const $ = (id) => document.getElementById(id);
  const esc = (s) => String(s == null ? '' : s)
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;').replace(/'/g, '&#39;');

  let state = null;
  let selected = new Set();
  let qKey = '';
  let customText = '';
  let actionBusy = false;
  let polling = false;
  let authed = false;
  let lastSessions = '';
  let lastMessages = '';
  let lastQuestion = '';
  let lastActive = '';
  let online = null;
  let toastTimer = 0;

  function toast(msg) {
    const t = $('toast');
    t.textContent = msg;
    t.classList.remove('hidden');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => t.classList.add('hidden'), 3200);
  }

  async function api(method, path, body) {
    try {
      const opts = { method, credentials: 'same-origin', headers: {} };
      if (body !== undefined) {
        opts.headers['Content-Type'] = 'application/json';
        opts.body = JSON.stringify(body);
      }
      const res = await fetch(path, opts);
      let data = null;
      try { data = await res.json(); } catch (e) { data = null; }
      return { status: res.status, data: data || {} };
    } catch (e) {
      return { status: 0, data: { error: 'PC injoignable' } };
    }
  }

  function setConn(ok) {
    if (online === ok) return;
    online = ok;
    const d = $('conn-dot');
    d.className = 'dot ' + (ok ? 'ok' : 'warn');
  }

  function showLogin(message) {
    const wasApp = !$('app').classList.contains('hidden');
    authed = false;
    $('app').classList.add('hidden');
    $('login').classList.remove('hidden');
    if (message) $('login-err').textContent = message;
    else if (wasApp) $('login-err').textContent = '';
    if (wasApp) {
      $('pin').value = '';
      setTimeout(() => { try { $('pin').focus(); } catch (e) {} }, 60);
    }
  }

  function showApp() {
    authed = true;
    $('login').classList.add('hidden');
    $('app').classList.remove('hidden');
    $('login-err').textContent = '';
  }

  function activeSession() {
    if (!state || !state.sessions) return null;
    return state.sessions.find((s) => s.id === state.activeId) ||
           state.sessions.find((s) => s.active) || null;
  }

  function applyState(s) {
    if (!s || s.ok === false) return;
    state = s;

    // Sessions : purge des identifiants disparus
    const ids = new Set((s.sessions || []).map((x) => x.id));
    selected = new Set([...selected].filter((id) => ids.has(id)));

    renderSessions();
    renderConversation();
    renderQuestion();
    renderComposerState();
  }

  function renderSessions() {
    const sessions = state.sessions || [];
    const json = JSON.stringify([sessions, [...selected].sort()]);
    if (json === lastSessions) return;
    lastSessions = json;
    const box = $('sessions');
    if (!sessions.length) {
      box.innerHTML = '<div class="empty">Aucune session ouverte dans OpenCode.</div>';
      return;
    }
    box.innerHTML = sessions.map((s) => `
      <div class="sess ${s.active ? 'active' : ''}">
        <label class="chk"><input type="checkbox" data-sel="${esc(s.id)}" ${selected.has(s.id) ? 'checked' : ''} aria-label="Sélectionner"></label>
        <button class="sess-main" data-open="${esc(s.id)}">
          <span class="sess-title">${esc(s.title || 'Sans titre')}</span>
          <span class="sess-state ${s.busy ? 'busy' : ''}">${s.active ? 'active' : ''}${s.active && s.busy ? ' · ' : ''}${s.busy ? '● en cours' : ''}</span>
        </button>
      </div>`).join('');
  }

  function renderConversation() {
    const active = activeSession();
    const title = active ? (active.title || 'Sans titre') : (state.activeId ? 'Session' : 'Aucune session');
    $('conv-title').textContent = title;
    const status = $('conv-status');
    if (state.connected === false) {
      status.textContent = 'OpenCode hors ligne';
      status.className = 'pill';
    } else if (!active) {
      status.textContent = '—';
      status.className = 'pill';
    } else if (state.busy) {
      status.textContent = 'En cours';
      status.className = 'pill busy';
    } else {
      status.textContent = 'Prête';
      status.className = 'pill ready';
    }

    const msgs = state.messages || [];
    const activeId = state.activeId || '';
    const key = JSON.stringify(msgs);
    const changed = key !== lastMessages || activeId !== lastActive;
    if (!changed) return;

    const main = $('main');
    const nearBottom = activeId !== lastActive ||
      (main.scrollHeight - main.scrollTop - main.clientHeight < 140);
    lastMessages = key;
    lastActive = activeId;

    const box = $('messages');
    if (!msgs.length) {
      box.innerHTML = '<div class="empty">Aucun message affiché pour cette session.</div>';
    } else {
      box.innerHTML = msgs.map((m) =>
        `<div class="msg ${esc(m.role || 'assistant')}">${esc(m.text || '')}</div>`).join('');
    }
    if (nearBottom) {
      requestAnimationFrame(() => { main.scrollTop = main.scrollHeight; });
    }
  }

  function renderQuestion() {
    const q = state.question;
    const card = $('question-card');
    if (!q) {
      card.classList.add('hidden');
      lastQuestion = '';
      qKey = '';
      customText = '';
      return;
    }
    card.classList.remove('hidden');
    const newKey = JSON.stringify([q.title, q.text, q.hint, (q.options || []).map((o) => [o.custom, o.type, o.label])]);
    if (newKey !== qKey) {
      qKey = newKey;
      customText = '';
      $('q-custom').value = '';
    }
    $('q-advance').disabled = actionBusy;
    const json = JSON.stringify(q);
    if (json === lastQuestion) return;
    lastQuestion = json;

    $('q-title').textContent = q.title || 'Question en attente';
    $('q-text').textContent = q.text || '';
    $('q-hint').textContent = q.hint || '';
    $('q-hint').style.display = q.hint ? '' : 'none';

    const prog = q.progress;
    const pEl = $('q-progress');
    if (prog && prog.count > 1) {
      pEl.textContent = 'Question ' + (prog.active + 1) + ' / ' + prog.count;
      pEl.classList.remove('hidden');
    } else {
      pEl.classList.add('hidden');
    }

    const opts = q.options || [];
    const box = $('q-options');
    box.innerHTML = opts.map((o, i) => `
      <button class="qopt ${o.picked ? 'picked' : ''} ${o.custom ? 'custom' : ''}" data-opt="${i}" ${o.disabled ? 'disabled' : ''}>
        <span class="qbox ${q.multi ? 'multi' : ''}">${o.picked ? '✓' : ''}</span>
        <span class="qopt-label">${esc(o.label || ('Choix ' + (i + 1)))}</span>
        ${o.shortcut ? `<span class="qkey">${esc(o.shortcut)}</span>` : ''}
      </button>`).join('');

    const customWrap = $('q-custom-wrap');
    if (q.custom) {
      customWrap.classList.remove('hidden');
      $('q-custom').value = customText;
    } else {
      customWrap.classList.add('hidden');
    }

    const adv = $('q-advance');
    adv.textContent = q.advance || 'Valider';
    adv.disabled = actionBusy;
  }

  function renderComposerState() {
    const label = $('send-target-label');
    const clear = $('clear-sel');
    const n = selected.size;
    if (n > 0) {
      label.textContent = 'Envoi vers ' + n + ' session' + (n > 1 ? 's' : '') + ' sélectionnée' + (n > 1 ? 's' : '');
      clear.classList.remove('hidden');
    } else {
      const active = activeSession();
      label.textContent = active
        ? 'Envoi vers : ' + (active.title || 'session active')
        : 'Aucune session active';
      clear.classList.add('hidden');
    }
    const busy = !!state.busy;
    const stop = $('stop-btn');
    if (busy && n === 0) stop.classList.remove('hidden');
    else stop.classList.add('hidden');

    const send = $('send-btn');
    send.disabled = actionBusy || !$('text').value.trim() ||
      (!state.activeId && n === 0) || (busy && n === 0);
    send.textContent = actionBusy ? 'Envoi…' : (n > 1 ? ('Envoyer à ' + n) : 'Envoyer');
  }

  async function refresh() {
    if (!authed || actionBusy || polling) return;
    polling = true;
    try {
      const r = await api('GET', '/api/state');
      if (r.status === 401) { setConn(false); showLogin('Session expirée, ressaisis le code PIN.'); return; }
      if (r.status === 0) { setConn(false); return; }
      setConn(true);
      if (r.data && r.data.ok) applyState(r.data);
    } finally {
      polling = false;
    }
  }

  async function selectSession(id) {
    if (actionBusy) return;
    const active = activeSession();
    if (active && active.id === id) return;
    actionBusy = true;
    try {
      const r = await api('POST', '/api/select', { id });
      if (r.status === 401) { showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); toast('PC injoignable'); return; }
      if (r.data && r.data.ok && r.data.state) applyState(r.data.state);
      else toast((r.data && r.data.error) || 'Sélection impossible');
    } finally {
      actionBusy = false;
      renderComposerState();
      renderQuestion();
    }
  }

  async function answer(payload) {
    if (actionBusy) return;
    actionBusy = true;
    renderQuestion();
    try {
      const r = await api('POST', '/api/answer', payload);
      if (r.status === 401) { showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); toast('PC injoignable'); return; }
      if (r.data && r.data.ok && r.data.state) {
        applyState(r.data.state);
      } else if (r.data && r.data.ok) {
        await refresh();
      } else {
        if (r.data && r.data.state) applyState(r.data.state);
        toast((r.data && r.data.error) || 'Réponse refusée');
      }
    } finally {
      actionBusy = false;
      lastQuestion = '';
      renderQuestion();
    }
  }

  async function sendPrompt() {
    if (actionBusy) return;
    const text = $('text').value.trim();
    if (!text) { toast('Écris une demande'); return; }
    const ids = selected.size ? [...selected] : (state && state.activeId ? [state.activeId] : []);
    if (!ids.length) { toast('Aucune session cible'); return; }
    actionBusy = true;
    renderComposerState();
    try {
      const r = await api('POST', '/api/send', { text, ids });
      if (r.status === 401) { showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); toast('PC injoignable'); return; }
      const results = (r.data && r.data.results) || [];
      const failed = results.filter((x) => !x.ok);
      const succeeded = results.filter((x) => x.ok).length;
      if (r.data && r.data.state) applyState(r.data.state);
      if (succeeded > 0) {
        $('text').value = '';
        autoGrow();
      }
      if (failed.length === 0 && r.data && r.data.ok !== false) {
        toast(succeeded > 1 ? ('Demande envoyée à ' + succeeded + ' sessions') : 'Demande envoyée');
      } else if (failed.length && succeeded > 0) {
        toast(succeeded + ' envoyée(s), ' + failed.length + ' échec(s) : ' +
          failed.map((f) => (f.title || 'session') + ' (' + (f.error || 'erreur') + ')').join(', '));
      } else if (failed.length) {
        toast('Échec : ' + failed.map((f) => (f.title || 'session') + ' (' + (f.error || 'erreur') + ')').join(', '));
      } else if (r.data && r.data.error) {
        toast(r.data.error);
      }
    } finally {
      actionBusy = false;
      renderComposerState();
    }
  }

  async function stopActive() {
    if (actionBusy) return;
    actionBusy = true;
    renderComposerState();
    try {
      const r = await api('POST', '/api/stop', {});
      if (r.status === 401) { showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); toast('PC injoignable'); return; }
      if (r.data && r.data.state) applyState(r.data.state);
      toast(r.data && r.data.ok ? 'Arrêt demandé' : ((r.data && r.data.error) || 'Rien à arrêter'));
    } finally {
      actionBusy = false;
      renderComposerState();
    }
  }

  function autoGrow() {
    const t = $('text');
    t.style.height = 'auto';
    t.style.height = Math.min(t.scrollHeight, 140) + 'px';
  }

  // ---- events ----
  $('login-form').addEventListener('submit', async (ev) => {
    ev.preventDefault();
    const pin = $('pin').value.replace(/\D/g, '');
    if (pin.length !== 6) { $('login-err').textContent = 'Le code PIN compte 6 chiffres.'; return; }
    const btn = $('login-btn');
    btn.disabled = true;
    try {
      const r = await api('POST', '/api/login', { pin });
      if (r.status === 200 && r.data && r.data.ok) {
        showApp();
        await refresh();
      } else {
        $('login-err').textContent = (r.data && r.data.error) || 'Connexion refusée';
        $('pin').value = '';
        $('pin').focus();
      }
    } finally {
      btn.disabled = false;
    }
  });

  $('logout').addEventListener('click', async () => {
    try { await api('POST', '/api/logout', {}); } catch (e) {}
    state = null;
    lastSessions = ''; lastMessages = ''; lastQuestion = ''; lastActive = '';
    showLogin('');
  });

  $('sessions').addEventListener('click', (ev) => {
    const btn = ev.target.closest ? ev.target.closest('[data-open]') : null;
    if (btn) selectSession(btn.getAttribute('data-open'));
  });

  $('sessions').addEventListener('change', (ev) => {
    const input = ev.target;
    if (!input || !input.getAttribute) return;
    const id = input.getAttribute('data-sel');
    if (!id) return;
    if (input.checked) selected.add(id); else selected.delete(id);
    lastSessions = '';
    renderSessions();
    renderComposerState();
  });

  $('clear-sel').addEventListener('click', () => {
    selected.clear();
    lastSessions = '';
    renderSessions();
    renderComposerState();
  });

  $('q-options').addEventListener('click', (ev) => {
    const btn = ev.target.closest ? ev.target.closest('[data-opt]') : null;
    if (!btn || btn.disabled) return;
    const i = Number(btn.getAttribute('data-opt'));
    const q = state && state.question;
    if (!q || !q.options || !q.options[i]) return;
    const opt = q.options[i];
    if (opt.custom) {
      $('q-custom').focus();
      return;
    }
    // En choix unique, recliquer une option deja choisie ne la decoche pas.
    if (opt.picked && !q.multi) return;
    answer({ pick: [i], advance: false });
  });

  $('q-custom').addEventListener('input', (ev) => {
    customText = ev.target.value;
  });

  $('q-advance').addEventListener('click', () => {
    const q = state && state.question;
    if (!q) return;
    const text = customText.trim();
    const picked = (q.options || []).some((o) => o.picked && !o.custom);
    if (!text && !picked) { toast('Choisis une réponse'); return; }
    if (text) {
      answer({ text, advance: true });
    } else {
      answer({ advance: true });
    }
  });

  $('text').addEventListener('input', () => { autoGrow(); renderComposerState(); });
  $('text').addEventListener('keydown', (ev) => {
    if (ev.key === 'Enter' && (ev.ctrlKey || ev.metaKey)) {
      ev.preventDefault();
      sendPrompt();
    }
  });
  $('send-btn').addEventListener('click', sendPrompt);
  $('stop-btn').addEventListener('click', stopActive);

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) refresh();
  });

  // ---- démarrage ----
  setTimeout(() => { try { $('pin').focus(); } catch (e) {} }, 100);
  (async () => {
    const r = await api('GET', '/api/state');
    if (r.status === 200 && r.data && r.data.ok) {
      setConn(true);
      showApp();
      applyState(r.data);
    } else if (r.status === 401) {
      showLogin('');
    } else if (r.status === 0) {
      setConn(false);
      showLogin('PC injoignable pour le moment.');
    } else {
      showLogin('');
    }
  })();
  setInterval(refresh, 2200);
})();
</script>
</body>
</html>
""";
}
