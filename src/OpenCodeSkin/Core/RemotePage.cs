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
#app{position:relative;display:flex;flex-direction:column;height:100dvh;}
header{display:flex;align-items:center;justify-content:space-between;gap:8px;padding:10px 14px;padding-top:calc(10px + env(safe-area-inset-top));background:#0f1118;border-bottom:1px solid var(--line);flex-shrink:0;}
.brand{display:flex;align-items:center;gap:8px;font-weight:600;font-size:14px;min-width:0;}
.head-actions{display:flex;align-items:center;gap:6px;flex-shrink:0;}
.dot{width:8px;height:8px;border-radius:50%;background:var(--muted);display:inline-block;flex-shrink:0;}
.dot.ok{background:var(--green);}
.dot.warn{background:var(--amber);}
.ghost{padding:6px 10px;border-radius:8px;border:1px solid var(--line);color:var(--muted);font-size:12px;background:transparent;}
.ghost.small{font-size:11px;padding:3px 8px;}
.icon-btn{font-size:15px;padding:4px 9px;line-height:1.2;}
.icon-btn.muted{opacity:.5;}
#offline{flex-shrink:0;background:rgba(230,167,60,.14);color:#f2c879;border-bottom:1px solid rgba(230,167,60,.35);padding:8px 14px;font-size:12.5px;text-align:center;}
#main{flex:1;overflow-y:auto;padding:10px 10px 16px;display:flex;flex-direction:column;gap:10px;-webkit-overflow-scrolling:touch;}
.card{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:10px 12px;}
.card-head{display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:6px;font-size:12px;font-weight:600;letter-spacing:.03em;color:var(--muted);text-transform:uppercase;}
.pill{font-size:11px;font-weight:600;padding:2px 8px;border-radius:99px;background:var(--card2);color:var(--muted);text-transform:none;letter-spacing:0;}
.pill.busy{color:#0b0d12;background:var(--amber);}
.pill.ready{color:var(--green);background:rgba(78,201,122,.14);}
/* sessions */
.sess-tools{display:flex;gap:6px;align-items:center;margin-bottom:6px;}
#sess-filter{flex:1;min-width:0;padding:8px 10px;border-radius:9px;border:1px solid var(--line);background:#0d0f17;font-size:14px;outline:none;}
#sess-filter:focus{border-color:var(--accent);}
#sess-all{flex-shrink:0;white-space:nowrap;}
#sess-all:disabled{opacity:.45;}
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
.msg.assistant.md{white-space:normal;}
.msg.user{background:var(--accent2);color:#fff;align-self:flex-end;border-bottom-right-radius:4px;max-width:88%;}
.msg.notice{align-self:center;background:transparent;color:var(--muted);font-size:12px;text-align:center;padding:2px 8px;}
.empty{color:var(--muted);font-size:13px;text-align:center;padding:12px 0;}
/* markdown */
.md > :first-child{margin-top:0;}
.md > :last-child{margin-bottom:0;}
.md p{margin:0 0 7px;}
.md ul,.md ol{margin:4px 0 8px;padding-left:20px;}
.md li{margin:2px 0;}
.md h1,.md h2,.md h3,.md h4,.md h5,.md h6{margin:8px 0 5px;line-height:1.25;}
.md h1{font-size:18px;}
.md h2{font-size:16.5px;}
.md h3{font-size:15.5px;}
.md blockquote{margin:6px 0;padding:4px 10px;border-left:3px solid var(--line);color:var(--muted);}
.md code{font-family:ui-monospace,SFMono-Regular,Consolas,monospace;font-size:12.5px;background:#0d1019;padding:1px 5px;border-radius:5px;}
.md a{color:var(--accent);text-decoration:underline;word-break:break-word;}
.md table{border-collapse:collapse;margin:6px 0;font-size:13px;display:block;overflow-x:auto;}
.md th,.md td{border:1px solid var(--line);padding:4px 7px;text-align:left;}
.md hr{border:0;border-top:1px solid var(--line);margin:8px 0;}
.codeblock{margin:8px 0;border:1px solid var(--line);border-radius:10px;overflow:hidden;background:#0b0d15;}
.codehead{display:flex;align-items:center;justify-content:space-between;gap:8px;padding:4px 8px 4px 10px;background:#141826;color:var(--muted);font-size:11px;}
.copy-code{padding:3px 8px;border-radius:6px;border:1px solid var(--line);color:var(--text);font-size:11px;background:var(--card2);}
.codeblock pre{margin:0;padding:10px;overflow-x:auto;font-family:ui-monospace,SFMono-Regular,Consolas,monospace;font-size:12.5px;line-height:1.45;white-space:pre;-webkit-overflow-scrolling:touch;}
.codeblock code{background:none;padding:0;border-radius:0;font-size:inherit;color:#dfe4f5;}
/* question */
.qcard{border-color:rgba(230,167,60,.5);background:#181521;}
.qcard.flash{animation:qflash 1.4s ease-out;}
@keyframes qflash{0%{box-shadow:0 0 0 3px rgba(230,167,60,.85);background:#2a2112;}100%{box-shadow:0 0 0 0 rgba(230,167,60,0);background:#181521;}}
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
.qactions{display:flex;align-items:center;gap:8px;}
.qactions .primary{margin-left:auto;}
.danger-ghost{color:#ffb3b3;border-color:rgba(224,93,93,.45);background:rgba(224,93,93,.12);padding:10px 12px;border-radius:12px;font-weight:600;font-size:13px;}
.danger-ghost:disabled,.primary:disabled{opacity:.45;}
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
.new-msg{position:absolute;left:50%;bottom:calc(112px + env(safe-area-inset-bottom));transform:translateX(-50%);background:var(--accent);color:#0b0d12;font-weight:600;font-size:12.5px;padding:7px 14px;border-radius:99px;box-shadow:0 4px 16px rgba(0,0,0,.5);z-index:20;white-space:nowrap;}
#toast{position:fixed;left:50%;bottom:calc(86px + env(safe-area-inset-bottom));transform:translateX(-50%);max-width:88vw;background:#232838;border:1px solid var(--line);color:var(--text);padding:9px 14px;border-radius:10px;font-size:13px;box-shadow:0 6px 24px rgba(0,0,0,.45);z-index:70;text-align:center;}
/* model + attachments */
.model-row{display:flex;gap:6px;align-items:center;margin-bottom:6px;}
.model-chip{flex:1;min-width:0;display:flex;align-items:center;gap:6px;padding:7px 10px;border-radius:10px;border:1px solid var(--line);background:#0d0f17;text-align:left;font-size:12.5px;}
.model-chip:disabled{opacity:.5;}
.model-chip .mlabel{color:var(--muted);flex-shrink:0;font-size:10.5px;text-transform:uppercase;letter-spacing:.04em;}
.model-chip .mname{flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;color:var(--text);font-weight:600;}
.model-chip .mchev{color:var(--muted);flex-shrink:0;}
.attach-btn{flex-shrink:0;padding:7px 10px;border-radius:10px;font-size:12.5px;}
.attach-btn:disabled{opacity:.5;}
.attach-list{display:flex;flex-wrap:wrap;gap:6px;margin-bottom:6px;}
.att-chip{display:flex;align-items:center;gap:6px;max-width:100%;padding:4px 4px 4px 9px;border-radius:9px;border:1px solid var(--line);background:var(--card2);font-size:12px;}
.att-name{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;max-width:150px;}
.att-sub{color:var(--muted);font-size:10px;flex-shrink:0;}
.att-x{width:20px;height:20px;border-radius:6px;background:rgba(224,93,93,.16);color:#ff9b9b;font-size:13px;line-height:1;flex-shrink:0;}
.att-x:disabled{opacity:.5;}
.sheet{position:fixed;inset:0;z-index:60;display:flex;align-items:flex-end;justify-content:center;}
.sheet-backdrop{position:absolute;inset:0;background:rgba(0,0,0,.55);}
.sheet-panel{position:relative;width:100%;max-width:520px;max-height:82dvh;display:flex;flex-direction:column;background:var(--card);border:1px solid var(--line);border-bottom:0;border-radius:18px 18px 0 0;padding:14px 12px calc(12px + env(safe-area-inset-bottom));box-shadow:0 -12px 40px rgba(0,0,0,.5);}
.sheet-head{display:flex;align-items:flex-start;justify-content:space-between;gap:8px;margin-bottom:8px;}
.sheet-title{font-size:16px;font-weight:600;}
.sheet-sub{font-size:12px;color:var(--muted);margin-top:2px;word-break:break-word;}
#model-filter{width:100%;padding:10px 12px;border-radius:10px;border:1px solid var(--line);background:#0d0f17;font-size:15px;outline:none;margin-bottom:8px;}
#model-filter:focus{border-color:var(--accent);}
.model-list{display:flex;flex-direction:column;gap:5px;overflow-y:auto;-webkit-overflow-scrolling:touch;min-height:60px;}
.model-opt{display:flex;align-items:center;gap:8px;width:100%;text-align:left;padding:11px 12px;border-radius:10px;border:1px solid var(--line);background:#111420;font-size:14px;}
.model-opt.active{border-color:var(--accent);background:rgba(122,162,247,.16);}
.model-opt:disabled{opacity:.5;}
.model-opt .mopt-name{flex:1;min-width:0;overflow-wrap:anywhere;}
.model-opt .mopt-tag{font-size:10.5px;color:var(--green);background:rgba(78,201,122,.12);padding:2px 6px;border-radius:99px;flex-shrink:0;}
.model-opt .mopt-check{color:var(--accent);font-weight:700;flex-shrink:0;}
.sheet-msg{min-height:18px;margin-top:8px;font-size:12.5px;color:var(--muted);text-align:center;}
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
    <div class="head-actions">
      <button id="mute" class="ghost icon-btn" type="button" title="Alertes vibration et son" aria-label="Alertes vibration et son" aria-pressed="true">🔔</button>
      <button id="logout" class="ghost" type="button">Verrouiller</button>
    </div>
  </header>
  <div id="offline" class="offline hidden" role="status"></div>
  <main id="main">
    <section class="card">
      <div class="card-head">
        <span>Sessions</span>
        <span id="sess-count" class="pill"></span>
      </div>
      <div class="sess-tools">
        <input id="sess-filter" type="search" placeholder="Filtrer les sessions…" autocomplete="off" aria-label="Filtrer les sessions">
        <button id="sess-all" class="ghost small" type="button">Tout cocher</button>
      </div>
      <div id="sessions"></div>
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
        <button id="q-refuse" class="danger-ghost" type="button">Refuser</button>
        <button id="q-advance" class="primary" type="button">Valider</button>
      </div>
    </section>
    <section class="card">
      <div class="card-head">
        <span id="conv-title">Conversation</span>
        <span id="conv-status" class="pill"></span>
      </div>
      <div id="messages"></div>
    </section>
  </main>
  <button id="new-msg-btn" class="new-msg hidden" type="button">↓ Nouveaux messages</button>
  <footer id="composer">
    <div class="send-target">
      <span id="send-target-label">Envoi vers la session active</span>
      <button id="clear-sel" class="ghost small hidden" type="button">Effacer la sélection</button>
    </div>
    <div class="model-row">
      <button id="model-btn" class="model-chip" type="button" aria-label="Choisir le modèle d'IA">
        <span class="mlabel">Modèle</span>
        <span id="model-name" class="mname">—</span>
        <span class="mchev" aria-hidden="true">▾</span>
      </button>
      <button id="attach-btn" class="ghost attach-btn" type="button" aria-label="Importer des fichiers">📎 Joindre</button>
      <input id="file-input" type="file" multiple class="hidden" aria-label="Choisir des fichiers à importer">
    </div>
    <div id="attach-list" class="attach-list hidden"></div>
    <div class="composer-row">
      <textarea id="text" rows="1" placeholder="Écrire une demande…"></textarea>
      <div class="actions">
        <button id="send-btn" class="primary" type="button">Envoyer</button>
        <button id="stop-btn" class="danger hidden" type="button">Arrêter</button>
      </div>
    </div>
  </footer>
</div>

<div id="model-sheet" class="sheet hidden" role="dialog" aria-modal="true" aria-labelledby="model-sheet-title">
  <div class="sheet-backdrop" id="model-backdrop"></div>
  <div class="sheet-panel">
    <div class="sheet-head">
      <div>
        <div id="model-sheet-title" class="sheet-title">Choisir le modèle d'IA</div>
        <div id="model-current" class="sheet-sub"></div>
      </div>
      <button id="model-close" class="ghost icon-btn" type="button" aria-label="Fermer">✕</button>
    </div>
    <input id="model-filter" type="search" placeholder="Filtrer les modèles…" autocomplete="off" aria-label="Filtrer les modèles">
    <div id="model-list" class="model-list"></div>
    <div id="model-msg" class="sheet-msg" role="status"></div>
  </div>
</div>

<div id="toast" class="hidden"></div>

<script>
(() => {
  const $ = (id) => document.getElementById(id);
  const esc = (s) => String(s == null ? '' : s)
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;').replace(/'/g, '&#39;');

  const LS = {
    muted: 'ocx.remote.v1.muted',
    draft: 'ocx.remote.v1.draft',
    targets: 'ocx.remote.v1.targets',
    filter: 'ocx.remote.v1.filter'
  };
  function lsGet(key, fallback) {
    try {
      const v = localStorage.getItem(key);
      return v == null ? fallback : v;
    } catch (e) { return fallback; }
  }
  function lsSet(key, value) {
    try {
      if (value == null || value === '') localStorage.removeItem(key);
      else localStorage.setItem(key, value);
    } catch (e) {}
  }
  function loadTargets() {
    try {
      const raw = lsGet(LS.targets, '[]');
      const arr = JSON.parse(raw);
      return Array.isArray(arr) ? arr.filter((x) => typeof x === 'string') : [];
    } catch (e) { return []; }
  }

  let state = null;
  let selected = new Set(loadTargets());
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
  let offlineKind = '';
  let toastTimer = 0;
  let showNewBtn = false;
  let hasUnread = false;
  let muted = lsGet(LS.muted, '') === '1';
  let filterText = lsGet(LS.filter, '');
  let everState = false;
  let prevBusy = false;
  let prevQuestionSig = '';
  let prevMessagesKey = '';
  let prevActive = '';
  let uploading = false;
  let modelBusy = false;
  let modelsLoading = false;
  let modelSheetOpen = false;
  let models = [];
  let modelFilter = '';

  function saveTargets() { lsSet(LS.targets, JSON.stringify([...selected])); }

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

  // ---- alertes (vibration + son Web Audio) ----
  let audioCtx = null;
  function unlockAudio() {
    try {
      if (!audioCtx) {
        const Ctx = window.AudioContext || window.webkitAudioContext;
        if (!Ctx) return;
        audioCtx = new Ctx();
      }
      if (audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
    } catch (e) {}
  }
  function beep(freqs, duration) {
    try {
      unlockAudio();
      if (!audioCtx) return;
      const now = audioCtx.currentTime;
      let t = now;
      for (const f of freqs) {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(f, t);
        gain.gain.setValueAtTime(0.0001, t);
        gain.gain.exponentialRampToValueAtTime(0.18, t + 0.02);
        gain.gain.exponentialRampToValueAtTime(0.0001, t + duration);
        osc.connect(gain);
        gain.connect(audioCtx.destination);
        osc.start(t);
        osc.stop(t + duration + 0.03);
        t += duration + 0.08;
      }
    } catch (e) {}
  }
  function vibrate(pattern) {
    try { if (navigator.vibrate) navigator.vibrate(pattern); } catch (e) {}
  }
  function alertSound(kind) {
    if (muted) return;
    if (kind === 'question') {
      vibrate([140, 70, 140]);
      beep([880, 1175], 0.16);
    } else {
      vibrate([90]);
      beep([660, 880], 0.13);
    }
  }
  function renderMute() {
    const b = $('mute');
    if (!b) return;
    b.textContent = muted ? '🔕' : '🔔';
    b.classList.toggle('muted', muted);
    b.setAttribute('aria-pressed', muted ? 'false' : 'true');
    b.title = muted ? 'Alertes désactivées' : 'Alertes vibration et son activées';
  }

  // ---- copie presse-papiers (repli hors contexte sécurisé) ----
  async function copyText(text) {
    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(text);
        return true;
      }
    } catch (e) {}
    let ok = false;
    try {
      const ta = document.createElement('textarea');
      ta.value = text;
      ta.setAttribute('readonly', '');
      ta.style.position = 'fixed';
      ta.style.top = '0';
      ta.style.left = '0';
      ta.style.opacity = '0';
      document.body.appendChild(ta);
      ta.focus();
      ta.select();
      try { ta.setSelectionRange(0, ta.value.length); } catch (e) {}
      ok = document.execCommand('copy');
      document.body.removeChild(ta);
    } catch (e) { ok = false; }
    return ok;
  }

  function setConn(ok, kind) {
    const k = ok ? (kind || '') : 'pc';
    if (online === ok && offlineKind === k) return;
    online = ok;
    offlineKind = k;
    const d = $('conn-dot');
    d.className = 'dot ' + (ok && k === '' ? 'ok' : 'warn');
    const banner = $('offline');
    if (!ok) {
      banner.textContent = 'PC injoignable — vérifie que le PC et OpenCode Skin sont allumés (nouvelle tentative…).';
      banner.classList.remove('hidden');
    } else if (k === 'opencode') {
      banner.textContent = 'OpenCode n\'est pas connecté sur le PC — ouvre OpenCode Desktop.';
      banner.classList.remove('hidden');
    } else {
      banner.classList.add('hidden');
    }
  }

  function showLogin(message) {
    const wasApp = !$('app').classList.contains('hidden');
    authed = false;
    modelSheetOpen = false;
    $('model-sheet').classList.add('hidden');
    $('app').classList.add('hidden');
    $('login').classList.remove('hidden');
    if (message) $('login-err').textContent = message;
    else if (wasApp) $('login-err').textContent = '';
    if (wasApp) {
      $('pin').value = '';
      setTimeout(() => { try { $('pin').focus(); } catch (e) {} }, 60);
    }
    updateTitle();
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

  function isNearBottom() {
    const main = $('main');
    return main.scrollHeight - main.scrollTop - main.clientHeight < 140;
  }

  function updateTitle() {
    let t = 'OpenCode Skin · Télécommande';
    if (authed && state) {
      const active = activeSession();
      const title = active ? (active.title || 'Sans titre') : '';
      if (state.question) t = '❓ Question en attente · OpenCode Skin';
      else if (state.busy) t = '⏳ En cours' + (title ? ' · ' + title : '') + ' · OpenCode Skin';
      else if (hasUnread) t = '💬 Nouveau message · OpenCode Skin';
      else if (title) t = title + ' · OpenCode Skin';
    }
    document.title = t;
  }

  function showNewMsgBtn() {
    showNewBtn = true;
    $('new-msg-btn').classList.remove('hidden');
  }
  function hideNewMsgBtn() {
    showNewBtn = false;
    $('new-msg-btn').classList.add('hidden');
  }

  function scrollToQuestion(flash) {
    const card = $('question-card');
    if (card.classList.contains('hidden')) return;
    requestAnimationFrame(() => {
      try { card.scrollIntoView({ behavior: 'smooth', block: 'start' }); }
      catch (e) { card.scrollIntoView(); }
      if (flash) {
        card.classList.remove('flash');
        void card.offsetWidth;
        card.classList.add('flash');
        setTimeout(() => card.classList.remove('flash'), 1500);
      }
    });
  }

  function applyState(s) {
    if (!s || s.ok === false) return;
    state = s;

    const ids = new Set((s.sessions || []).map((x) => x.id));
    const beforeSel = selected.size;
    selected = new Set([...selected].filter((id) => ids.has(id)));
    if (selected.size !== beforeSel) saveTargets();

    const qSig = s.question
      ? JSON.stringify([s.question.title, s.question.text, s.question.progress,
                        (s.question.options || []).map((o) => o.label)])
      : '';
    const msgs = s.messages || [];
    const msgKey = JSON.stringify(msgs);
    const activeId = s.activeId || '';
    const newQuestion = !!s.question && qSig !== prevQuestionSig;
    const msgsChanged = msgKey !== prevMessagesKey;
    const lastIsAssistant = msgs.length > 0 && msgs[msgs.length - 1].role === 'assistant';
    const finished = msgsChanged && !s.busy && !s.question &&
      ((prevBusy && activeId === prevActive) ||
       (activeId === prevActive && lastIsAssistant));

    if (everState) {
      if (newQuestion) alertSound('question');
      if (finished) {
        if (document.hidden || !isNearBottom() || activeId !== prevActive) {
          hasUnread = true;
          alertSound('done');
        }
      }
    } else {
      everState = true;
    }
    prevBusy = !!s.busy;
    prevQuestionSig = qSig;
    prevMessagesKey = msgKey;
    prevActive = activeId;

    renderSessions();
    renderQuestion();
    renderConversation();
    renderComposerState();
    if (modelSheetOpen && !modelBusy && !modelsLoading) {
      $('model-current').textContent = 'Actuel : ' + ((s && s.model) || '—');
      if (models.length) renderModelList();
    }
    if (s.question && newQuestion) scrollToQuestion(true);
    updateTitle();
  }

  function visibleSessions() {
    const all = (state && state.sessions) || [];
    const q = filterText.trim().toLowerCase();
    if (!q) return all;
    return all.filter((s) =>
      (s.title || 'Sans titre').toLowerCase().includes(q) ||
      String(s.id || '').toLowerCase().includes(q));
  }

  function renderSessions() {
    const sessions = (state && state.sessions) || [];
    const vis = visibleSessions();
    const key = JSON.stringify([sessions, [...selected].sort(), filterText]);
    if (key === lastSessions) return;
    lastSessions = key;
    const box = $('sessions');
    const count = $('sess-count');
    if (count) {
      count.textContent = sessions.length
        ? (selected.size
          ? selected.size + ' / ' + sessions.length + ' coché' + (selected.size > 1 ? 's' : '')
          : sessions.length + ' session' + (sessions.length > 1 ? 's' : ''))
        : '';
    }
    const allBtn = $('sess-all');
    if (allBtn) {
      const visIds = vis.map((s) => s.id);
      const allPicked = visIds.length > 0 && visIds.every((id) => selected.has(id));
      allBtn.textContent = allPicked ? 'Tout décocher' : 'Tout cocher';
      allBtn.disabled = visIds.length === 0;
      allBtn.classList.toggle('hidden', sessions.length === 0);
    }
    if (!sessions.length) {
      box.innerHTML = '<div class="empty">Aucune session ouverte dans OpenCode.</div>';
      return;
    }
    if (!vis.length) {
      box.innerHTML = '<div class="empty">Aucune session ne correspond au filtre.</div>';
      return;
    }
    box.innerHTML = vis.map((s) => `
      <div class="sess ${s.active ? 'active' : ''}">
        <label class="chk"><input type="checkbox" data-sel="${esc(s.id)}" ${selected.has(s.id) ? 'checked' : ''} aria-label="Sélectionner"></label>
        <button class="sess-main" data-open="${esc(s.id)}">
          <span class="sess-title">${esc(s.title || 'Sans titre')}</span>
          <span class="sess-state ${s.busy ? 'busy' : ''}">${s.active ? 'active' : ''}${s.active && s.busy ? ' · ' : ''}${s.busy ? '● en cours' : ''}</span>
        </button>
      </div>`).join('');
  }

  function renderMarkdownMessage(m, mi) {
    const html = String(m.html || '');
    const code = m.code || [];
    const parts = html.split(/\u0000CODE(\d+)\u0000/);
    let out = '';
    for (let i = 0; i < parts.length; i++) {
      if (i % 2 === 0) {
        out += parts[i];
      } else {
        const ci = Number(parts[i]);
        const c = code[ci] || { lang: '', text: '' };
        out += '<div class="codeblock"><div class="codehead"><span>' + esc(c.lang || 'code') +
          '</span><button type="button" class="copy-code" data-mi="' + mi + '" data-ci="' + ci +
          '">Copier</button></div><pre><code>' + esc(c.text || '') + '</code></pre></div>';
      }
    }
    return out;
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
    const nearBottom = activeId !== lastActive || isNearBottom();
    const hadPrev = lastMessages !== '';
    lastMessages = key;
    lastActive = activeId;

    const box = $('messages');
    if (!msgs.length) {
      box.innerHTML = '<div class="empty">Aucun message affiché pour cette session.</div>';
    } else {
      box.innerHTML = msgs.map((m, mi) => {
        const role = m.role || 'assistant';
        if (role === 'assistant' && m.html) {
          return '<div class="msg assistant md" data-mi="' + mi + '">' + renderMarkdownMessage(m, mi) + '</div>';
        }
        return '<div class="msg ' + esc(role) + '">' + esc(m.text || '') + '</div>';
      }).join('');
    }
    if (nearBottom) {
      hasUnread = false;
      hideNewMsgBtn();
      requestAnimationFrame(() => { main.scrollTop = main.scrollHeight; });
    } else if (hadPrev) {
      showNewMsgBtn();
    }
    updateTitle();
  }

  function renderQuestion() {
    const q = state.question;
    const card = $('question-card');
    if (!q) {
      card.classList.add('hidden');
      card.classList.remove('flash');
      lastQuestion = '';
      qKey = '';
      customText = '';
      $('q-custom').value = '';
      return;
    }
    card.classList.remove('hidden');
    const newKey = JSON.stringify([q.title, q.text, q.hint, (q.options || []).map((o) => [o.custom, o.type, o.label])]);
    if (newKey !== qKey) {
      qKey = newKey;
      customText = '';
      $('q-custom').value = '';
    }
    const json = JSON.stringify(q);
    $('q-advance').disabled = actionBusy;
    $('q-refuse').disabled = actionBusy;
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
      <button class="qopt ${o.picked ? 'picked' : ''} ${o.custom ? 'custom' : ''}" type="button" data-opt="${i}" ${o.disabled ? 'disabled' : ''}>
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
    $('q-refuse').disabled = actionBusy;
  }

  function renderAttachments() {
    const box = $('attach-list');
    const atts = (state && state.attachments) || [];
    if (!atts.length) {
      box.classList.add('hidden');
      box.innerHTML = '';
      return;
    }
    box.classList.remove('hidden');
    const disabled = (actionBusy || uploading || modelBusy) ? 'disabled' : '';
    box.innerHTML = atts.map((a, i) => {
      const title = a.title || ('Fichier ' + (i + 1));
      const sub = a.subtitle ? `<span class="att-sub">${esc(a.subtitle)}</span>` : '';
      return `<span class="att-chip"><span class="att-name" title="${esc(title)}">${esc(title)}</span>${sub}<button class="att-x" type="button" data-att="${i}" aria-label="Retirer ${esc(title)}" ${disabled}>×</button></span>`;
    }).join('');
  }

  function renderComposerState() {
    const label = $('send-target-label');
    const clear = $('clear-sel');
    const n = selected.size;
    const active = activeSession();
    const activeId = state ? state.activeId : '';
    const atts = (state && state.attachments) || [];
    if (n > 0) {
      label.textContent = 'Envoi vers ' + n + ' session' + (n > 1 ? 's' : '') + ' sélectionnée' + (n > 1 ? 's' : '');
      clear.classList.remove('hidden');
    } else {
      label.textContent = active
        ? 'Envoi vers : ' + (active.title || 'session active')
        : 'Aucune session active';
      clear.classList.add('hidden');
    }
    if (atts.length && !(n === 1 && selected.has(activeId))) {
      label.textContent = n > 0
        ? 'Pièces jointes : envoi vers la session active uniquement'
        : 'Pièces jointes vers : ' + (active ? (active.title || 'session active') : 'la session active');
    }

    const connected = !!state && state.connected !== false;
    const offline = !state || state.connected === false;
    const modelBtn = $('model-btn');
    const modelName = $('model-name');
    const currentModel = (state && state.model) || '';
    modelName.textContent = currentModel || (offline ? 'OpenCode hors ligne' : 'Modèle indisponible');
    modelBtn.disabled = actionBusy || uploading || modelBusy || offline || !currentModel;

    const attachBtn = $('attach-btn');
    attachBtn.textContent = uploading ? 'Envoi…' : '📎 Joindre';
    attachBtn.disabled = actionBusy || uploading || modelBusy || !connected;

    const busy = !!(state && state.busy);
    const stop = $('stop-btn');
    if (busy && n === 0) stop.classList.remove('hidden');
    else stop.classList.add('hidden');

    const send = $('send-btn');
    send.disabled = actionBusy || uploading || modelBusy || !$('text').value.trim() ||
      (!activeId && n === 0) || (busy && n === 0);
    send.textContent = actionBusy ? 'Envoi…' : (uploading ? 'Import…' : (n > 1 ? ('Envoyer à ' + n) : 'Envoyer'));
    renderAttachments();
  }

  // ---- modeles ----
  function normModel(s) {
    return String(s || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/\s+/g, ' ').trim();
  }
  function stripModelTag(s) {
    return normModel(s).replace(/\s+(gratuit|free)$/, '').trim();
  }
  function isCurrentModel(name) {
    const cur = state && state.model;
    if (!cur) return false;
    return stripModelTag(cur) === stripModelTag(name);
  }

  function renderModelList() {
    const box = $('model-list');
    if (!box) return;
    const q = normModel(modelFilter);
    const rows = (models || []).filter((m) =>
      !q || normModel(m.name).includes(q) || normModel(m.tag).includes(q));
    if (!rows.length) {
      box.innerHTML = '<div class="empty">Aucun modèle ne correspond au filtre.</div>';
      return;
    }
    const disabled = modelBusy ? 'disabled' : '';
    box.innerHTML = rows.map((m) => {
      const active = isCurrentModel(m.name);
      const tag = m.tag ? `<span class="mopt-tag">${esc(m.tag)}</span>` : '';
      const check = active ? '<span class="mopt-check" aria-label="Modèle actuel">✓</span>' : '';
      return `<button class="model-opt ${active ? 'active' : ''}" type="button" data-model="${esc(m.name)}" ${disabled}>
        <span class="mopt-name">${esc(m.name)}</span>${tag}${check}
      </button>`;
    }).join('');
  }

  function openModelSheet() {
    if (actionBusy || uploading || modelBusy) return;
    if (!state || state.connected === false || !state.model) {
      toast('Modèle indisponible');
      return;
    }
    modelSheetOpen = true;
    models = [];
    modelFilter = '';
    $('model-filter').value = '';
    $('model-list').innerHTML = '';
    $('model-msg').textContent = '';
    $('model-current').textContent = 'Actuel : ' + (state.model || '—');
    $('model-sheet').classList.remove('hidden');
    setTimeout(() => { try { $('model-filter').focus(); } catch (e) {} }, 80);
    loadModels();
  }

  function closeModelSheet() {
    modelSheetOpen = false;
    $('model-sheet').classList.add('hidden');
  }

  async function loadModels() {
    if (modelsLoading) return;
    modelsLoading = true;
    modelBusy = true;
    renderComposerState();
    $('model-msg').textContent = 'Chargement des modèles…';
    try {
      const r = await api('GET', '/api/models');
      if (r.status === 401) { closeModelSheet(); showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); $('model-msg').textContent = 'PC injoignable'; return; }
      if (!r.data || !r.data.ok) {
        $('model-msg').textContent = (r.data && r.data.error) || 'Liste des modèles indisponible';
        return;
      }
      models = Array.isArray(r.data.models) ? r.data.models : [];
      const cur = (state && state.model) || (r.data.current && r.data.current.model) || '';
      $('model-current').textContent = 'Actuel : ' + (cur || '—');
      $('model-msg').textContent = models.length ? '' : 'Aucun modèle disponible';
      renderModelList();
    } finally {
      modelsLoading = false;
      modelBusy = false;
      if (modelSheetOpen) renderModelList();
      renderComposerState();
    }
  }

  async function selectModel(name) {
    if (!name || modelBusy) return;
    modelBusy = true;
    if (modelSheetOpen) renderModelList();
    renderComposerState();
    $('model-msg').textContent = 'Sélection de ' + name + '…';
    try {
      const r = await api('POST', '/api/model', { name });
      if (r.status === 401) { closeModelSheet(); showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); $('model-msg').textContent = 'PC injoignable'; return; }
      if (r.data && r.data.state) applyState(r.data.state);
      if (r.data && r.data.ok) {
        $('model-msg').textContent = '';
        modelBusy = false;
        closeModelSheet();
        toast('Modèle : ' + ((state && state.model) || name));
        return;
      }
      const msg = (r.data && r.data.error) || 'Sélection impossible';
      $('model-msg').textContent = msg;
      if (!modelSheetOpen) toast(msg);
    } finally {
      modelBusy = false;
      if (modelSheetOpen) renderModelList();
      renderComposerState();
    }
  }

  // ---- pieces jointes ----
  async function uploadRemoteFile(file) {
    let res;
    try {
      res = await fetch('/api/attach?name=' + encodeURIComponent(file.name || 'fichier'), {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/octet-stream' },
        body: file
      });
    } catch (e) {
      return { status: 0, data: { error: 'PC injoignable' } };
    }
    let data = null;
    try { data = await res.json(); } catch (e) { data = null; }
    return { status: res.status, data: data || {} };
  }

  async function importFiles(fileList) {
    const files = Array.from(fileList || []);
    if (!files.length || uploading) return;
    if (!state || state.connected === false) { toast('OpenCode n\'est pas connecté'); return; }
    const maxBytes = 20 * 1024 * 1024;
    const accepted = [];
    for (const f of files.slice(0, 8)) {
      if (!f.size) { toast(f.name + ' est vide'); continue; }
      if (f.size > maxBytes) { toast(f.name + ' dépasse 20 Mo'); continue; }
      accepted.push(f);
    }
    if (!accepted.length) return;
    uploading = true;
    renderComposerState();
    let okCount = 0;
    let lastError = '';
    try {
      for (const file of accepted) {
        const r = await uploadRemoteFile(file);
        if (r.status === 401) { showLogin('Session expirée.'); return; }
        if (r.status === 0) { setConn(false); toast('PC injoignable'); break; }
        if (r.data && r.data.state) applyState(r.data.state);
        if (r.data && r.data.ok) okCount++;
        else lastError = (r.data && r.data.error) || ('Import impossible : ' + file.name);
      }
      if (okCount > 0 && !lastError) {
        toast(okCount > 1 ? okCount + ' fichiers importés' : 'Fichier importé');
      } else if (okCount > 0 && lastError) {
        toast(okCount + ' importé(s), erreur : ' + lastError);
      } else if (lastError) {
        toast(lastError);
      }
    } finally {
      uploading = false;
      renderComposerState();
    }
  }

  async function removeAttachment(index) {
    if (actionBusy || uploading || modelBusy) return;
    actionBusy = true;
    renderComposerState();
    renderQuestion();
    try {
      const r = await api('POST', '/api/detach', { index });
      if (r.status === 401) { showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); toast('PC injoignable'); return; }
      if (r.data && r.data.state) applyState(r.data.state);
      if (r.data && r.data.ok) toast('Pièce jointe retirée');
      else toast((r.data && r.data.error) || 'Retrait impossible');
    } finally {
      actionBusy = false;
      renderComposerState();
      renderQuestion();
    }
  }

  async function refresh() {
    if (!authed || actionBusy || uploading || modelBusy || polling) return;
    polling = true;
    try {
      const r = await api('GET', '/api/state');
      if (r.status === 401) { setConn(false); showLogin('Session expirée, ressaisis le code PIN.'); return; }
      if (r.status === 0) { setConn(false); return; }
      if (r.data && r.data.ok) {
        if (r.data.connected === false) setConn(true, 'opencode');
        else setConn(true, '');
        applyState(r.data);
      } else {
        setConn(true, 'opencode');
      }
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
      renderComposerState();
      updateTitle();
    }
  }

  async function dismissQuestion() {
    if (actionBusy) return;
    actionBusy = true;
    renderQuestion();
    try {
      const r = await api('POST', '/api/dismiss', {});
      if (r.status === 401) { showLogin('Session expirée.'); return; }
      if (r.status === 0) { setConn(false); toast('PC injoignable'); return; }
      if (r.data && r.data.state) applyState(r.data.state);
      if (r.data && r.data.ok) toast('Question refusée');
      else toast((r.data && r.data.error) || 'Refus impossible');
    } finally {
      actionBusy = false;
      lastQuestion = '';
      renderQuestion();
      renderComposerState();
      updateTitle();
    }
  }

  async function sendPrompt() {
    if (actionBusy) return;
    const text = $('text').value.trim();
    if (!text) { toast('Écris une demande'); return; }
    const ids = selected.size ? [...selected] : (state && state.activeId ? [state.activeId] : []);
    if (!ids.length) { toast('Aucune session cible'); return; }
    const atts = (state && state.attachments) || [];
    if (atts.length && !(ids.length === 1 && ids[0] === state.activeId)) {
      toast('Retire la sélection multiple : les pièces jointes ne peuvent être envoyées qu\'à la session active');
      return;
    }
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
        lsSet(LS.draft, '');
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
  document.addEventListener('pointerdown', unlockAudio, { passive: true });
  document.addEventListener('touchstart', unlockAudio, { passive: true });

  $('login-form').addEventListener('submit', async (ev) => {
    ev.preventDefault();
    const pin = $('pin').value.replace(/\D/g, '');
    if (pin.length !== 6) { $('login-err').textContent = 'Le code PIN compte 6 chiffres.'; return; }
    const btn = $('login-btn');
    btn.disabled = true;
    try {
      const r = await api('POST', '/api/login', { pin });
      if (r.status === 200 && r.data && r.data.ok) {
        unlockAudio();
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
    hasUnread = false;
    hideNewMsgBtn();
    closeModelSheet();
    showLogin('');
  });

  $('mute').addEventListener('click', () => {
    muted = !muted;
    lsSet(LS.muted, muted ? '1' : '');
    renderMute();
    if (!muted) { unlockAudio(); toast('Alertes activées'); }
    else toast('Alertes désactivées');
  });

  $('sess-filter').addEventListener('input', (ev) => {
    filterText = ev.target.value || '';
    lsSet(LS.filter, filterText);
    lastSessions = '';
    renderSessions();
  });

  $('sess-all').addEventListener('click', () => {
    const vis = visibleSessions();
    if (!vis.length) return;
    const allPicked = vis.every((s) => selected.has(s.id));
    for (const s of vis) {
      if (allPicked) selected.delete(s.id);
      else selected.add(s.id);
    }
    saveTargets();
    lastSessions = '';
    renderSessions();
    renderComposerState();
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
    saveTargets();
    lastSessions = '';
    renderSessions();
    renderComposerState();
  });

  $('clear-sel').addEventListener('click', () => {
    selected.clear();
    saveTargets();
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

  $('q-refuse').addEventListener('click', dismissQuestion);

  $('messages').addEventListener('click', async (ev) => {
    const btn = ev.target && ev.target.closest ? ev.target.closest('.copy-code') : null;
    if (!btn || !state) return;
    const mi = Number(btn.getAttribute('data-mi'));
    const ci = Number(btn.getAttribute('data-ci'));
    const m = (state.messages || [])[mi];
    const c = m && m.code ? m.code[ci] : null;
    if (!c) return;
    const ok = await copyText(c.text || '');
    if (ok) {
      const old = btn.textContent;
      btn.textContent = 'Copié ✓';
      setTimeout(() => { btn.textContent = old || 'Copier'; }, 1400);
    } else {
      toast('Copie impossible');
    }
  });

  $('main').addEventListener('scroll', () => {
    if (isNearBottom()) {
      if (showNewBtn) hideNewMsgBtn();
      if (hasUnread) { hasUnread = false; updateTitle(); }
    }
  }, { passive: true });

  $('new-msg-btn').addEventListener('click', () => {
    const main = $('main');
    try { main.scrollTo({ top: main.scrollHeight, behavior: 'smooth' }); }
    catch (e) { main.scrollTop = main.scrollHeight; }
    hasUnread = false;
    hideNewMsgBtn();
    updateTitle();
  });

  $('text').addEventListener('input', () => {
    autoGrow();
    renderComposerState();
    lsSet(LS.draft, $('text').value);
  });
  $('text').addEventListener('keydown', (ev) => {
    if (ev.key === 'Enter' && (ev.ctrlKey || ev.metaKey)) {
      ev.preventDefault();
      sendPrompt();
    }
  });
  $('send-btn').addEventListener('click', sendPrompt);
  $('stop-btn').addEventListener('click', stopActive);

  $('model-btn').addEventListener('click', openModelSheet);
  $('model-close').addEventListener('click', closeModelSheet);
  $('model-backdrop').addEventListener('click', closeModelSheet);
  $('model-filter').addEventListener('input', (ev) => {
    modelFilter = ev.target.value || '';
    renderModelList();
  });
  $('model-list').addEventListener('click', (ev) => {
    const btn = ev.target && ev.target.closest ? ev.target.closest('[data-model]') : null;
    if (btn && !btn.disabled) selectModel(btn.getAttribute('data-model'));
  });
  document.addEventListener('keydown', (ev) => {
    if (ev.key === 'Escape' && modelSheetOpen) closeModelSheet();
  });

  $('attach-btn').addEventListener('click', () => {
    if (actionBusy || uploading || modelBusy) return;
    $('file-input').click();
  });
  $('file-input').addEventListener('change', (ev) => {
    const files = Array.from(ev.target.files || []);
    ev.target.value = '';
    importFiles(files);
  });
  $('attach-list').addEventListener('click', (ev) => {
    const btn = ev.target && ev.target.closest ? ev.target.closest('[data-att]') : null;
    if (!btn || btn.disabled) return;
    removeAttachment(Number(btn.getAttribute('data-att')));
  });

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) refresh();
  });

  // ---- démarrage ----
  renderMute();
  $('sess-filter').value = filterText;
  $('text').value = lsGet(LS.draft, '');
  autoGrow();
  renderComposerState();
  setTimeout(() => { try { $('pin').focus(); } catch (e) {} }, 100);
  (async () => {
    const r = await api('GET', '/api/state');
    if (r.status === 200 && r.data && r.data.ok) {
      showApp();
      if (r.data.connected === false) setConn(true, 'opencode');
      else setConn(true, '');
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
