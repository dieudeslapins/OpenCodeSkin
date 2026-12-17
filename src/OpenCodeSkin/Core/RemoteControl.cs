using System.Text.Json;

namespace OpenCodeSkin.Core;

/// <summary>Scripts injectés via CDP pour piloter OpenCode depuis le téléphone.</summary>
public static class RemoteControl
{
    private static string Js(string value) => JsonSerializer.Serialize(value);

    /// <summary>
    /// Lit l'état de l'interface : onglets ouverts, messages visibles de la
    /// session active et éventuelle question à choix multiples en attente.
    /// Renvoie une chaîne JSON.
    /// </summary>
    public const string StateScript = """
(() => {
  const clean = (s, n) => {
    s = (s || '').replace(/\u00a0/g, ' ').replace(/[ \t]+\r?\n/g, '\n').replace(/\n{3,}/g, '\n\n').trim();
    return n && s.length > n ? s.slice(0, n) + '…' : s;
  };
  const escHtml = (s) => String(s == null ? '' : s)
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;').replace(/'/g, '&#39;');
  // Serialise le Markdown rendu par OpenCode en HTML restreint (liste blanche)
  // et extrait les blocs de code a part (placeholders CODE0, CODE1...).
  const serializeMd = (root, code) => {
    const allowed = {
      P: 1, BR: 1, UL: 1, OL: 1, LI: 1, STRONG: 1, EM: 1, B: 1, I: 1, CODE: 1,
      BLOCKQUOTE: 1, H1: 1, H2: 1, H3: 1, H4: 1, H5: 1, H6: 1,
      TABLE: 1, THEAD: 1, TBODY: 1, TR: 1, TH: 1, TD: 1, HR: 1, A: 1, DEL: 1, S: 1
    };
    const walk = (node) => {
      if (node.nodeType === 3) return escHtml(node.nodeValue);
      if (node.nodeType !== 1) return '';
      const tag = node.tagName.toUpperCase();
      if (tag === 'PRE') {
        const codeEl = node.querySelector('code');
        let lang = '';
        const cls = (codeEl && codeEl.getAttribute('class')) || node.getAttribute('class') || '';
        const m = cls.match(/(?:language|lang)-([a-z0-9_+#.-]+)/i);
        if (m) lang = m[1];
        if (!lang) lang = node.getAttribute('data-language') || (codeEl && codeEl.getAttribute('data-language')) || '';
        const raw = (codeEl || node).innerText || (codeEl || node).textContent || '';
        code.push({ lang: clean(lang, 24), text: raw.replace(/\r\n/g, '\n').replace(/\n$/, '') });
        return '\u0000CODE' + (code.length - 1) + '\u0000';
      }
      if (tag === 'INPUT') {
        return node.getAttribute('type') === 'checkbox' ? (node.checked ? '☑ ' : '☐ ') : '';
      }
      if (tag === 'IMG') {
        const alt = node.getAttribute('alt') || '';
        return alt ? escHtml(alt) : '';
      }
      let inner = '';
      const children = Array.from(node.childNodes);
      for (const child of children) inner += walk(child);
      if (tag === 'A') {
        const href = node.getAttribute('href') || '';
        if (/^https?:\/\//i.test(href)) {
          return '<a href="' + escHtml(href) + '" target="_blank" rel="noopener noreferrer">' + inner + '</a>';
        }
        return inner;
      }
      if (tag === 'CODE') return '<code>' + inner + '</code>';
      if (allowed[tag]) {
        if (tag === 'BR' || tag === 'HR') return '<' + tag.toLowerCase() + '>';
        return '<' + tag.toLowerCase() + '>' + inner + '</' + tag.toLowerCase() + '>';
      }
      return inner;
    };
    let out = '';
    const children = Array.from(root.childNodes);
    for (const child of children) out += walk(child);
    return out.trim();
  };
  const tabEls = Array.from(document.querySelectorAll('[data-titlebar-tab]'));
  const sessions = [];
  for (const el of tabEls) {
    const a = el.querySelector('a[data-slot="tab-link"], a[href]');
    const href = a ? (a.getAttribute('href') || '') : '';
    const m = href.match(/\/session\/([^\/?#]+)/);
    const id = m ? decodeURIComponent(m[1]) : (el.getAttribute('data-session-id') || '');
    if (!id) continue;
    sessions.push({
      id,
      title: clean(el.querySelector('[data-slot="tab-title"]') ? el.querySelector('[data-slot="tab-title"]').textContent : '', 90) || 'Sans titre',
      busy: el.getAttribute('data-status') === 'busy',
      active: el.getAttribute('data-active') === 'true'
    });
  }
  const activeTab = sessions.find((s) => s.active) || null;

  const rows = Array.from(document.querySelectorAll('[data-timeline-row]'));
  const msgs = [];
  for (const el of rows) {
    const kind = (el.getAttribute('data-timeline-row') || '').toLowerCase();
    if (!kind || kind === 'turn-gap' || kind === 'bottom-spacer' || kind.indexOf('gap') >= 0) continue;
    let idx = 0;
    let p = el;
    for (let k = 0; k < 4 && p; k++) {
      if (p.hasAttribute && p.hasAttribute('data-index')) {
        idx = parseInt(p.getAttribute('data-index'), 10) || 0;
        break;
      }
      p = p.parentElement;
    }
    let role = '';
    let text = '';
    let html = '';
    const code = [];
    if (kind.indexOf('user') >= 0) {
      role = 'user';
      const u = el.querySelector('[data-component="user-message"]');
      text = clean(u ? (u.innerText || u.textContent) : (el.innerText || el.textContent), 6000);
    } else if (kind.indexOf('notice') >= 0 || kind.indexOf('compact') >= 0) {
      role = 'notice';
      const u = el.querySelector('[data-component="markdown"]') || el;
      text = clean(u.innerText || u.textContent, 1200);
    } else if (kind.indexOf('assistant') >= 0 || kind.indexOf('tool') >= 0) {
      const body = el.querySelector('[data-component="markdown"], [data-component="text-part"]');
      if (!body) continue;
      role = 'assistant';
      const md = el.querySelector('[data-component="markdown"]') || body;
      text = clean(md.innerText || md.textContent, 6000);
      html = serializeMd(md, code);
    } else {
      const u = el.querySelector('[data-component="user-message"]');
      if (u) { role = 'user'; text = clean(u.innerText || u.textContent, 6000); }
      else {
        const body = el.querySelector('[data-component="markdown"], [data-component="text-part"]');
        if (!body) continue;
        role = 'assistant';
        const md = el.querySelector('[data-component="markdown"]') || body;
        text = clean(md.innerText || md.textContent, 6000);
        html = serializeMd(md, code);
      }
    }
    if (!text && !html) continue;
    msgs.push({ idx, role, text, html, code });
  }
  msgs.sort((a, b) => a.idx - b.idx);
  const messages = msgs.slice(-14).map((m) => ({ role: m.role, text: m.text, html: m.html, code: m.code }));

  let question = null;
  const dock = document.querySelector('[data-component="dock-prompt"][data-kind="question"]');
  if (dock) {
    const txt = (el, n) => clean(el ? (el.innerText || el.textContent) : '', n);
    const slot = (name) => dock.querySelector('[data-slot="' + name + '"]');
    const optEls = Array.from(dock.querySelectorAll('[data-slot="question-option"]'));
    const options = optEls.map((el) => {
      const main = el.querySelector('[data-slot="question-option-main"]') || el;
      const labelEl = main.querySelector('[data-slot="question-option-label"], [data-slot="option-label"], [data-slot="question-option-text"]');
      const box = el.querySelector('[data-slot="question-option-box"]');
      const key = el.querySelector('[data-slot="question-option-key"], [data-slot="question-option-shortcut"]');
      let type = (box && box.getAttribute('data-type')) || el.getAttribute('data-type') || '';
      if (!type) type = el.querySelector('[role="checkbox"]') ? 'checkbox' : 'radio';
      return {
        label: txt(labelEl || main, 600),
        picked: el.getAttribute('data-picked') === 'true',
        disabled: el.getAttribute('data-disabled') === 'true' || el.disabled === true || el.getAttribute('aria-disabled') === 'true',
        custom: el.getAttribute('data-custom') === 'true',
        type,
        shortcut: txt(key, 8)
      };
    });
    // Deux variantes d'interface : classique (bouton dans question-footer-actions
    // avec question-advance-labels) et experimentale (question-advance).
    let adv = dock.querySelector('[data-slot="question-advance"]');
    if (!adv) {
      const labelsBtn = dock.querySelector('[data-slot="question-advance-labels"]');
      if (labelsBtn) adv = labelsBtn.closest('button');
    }
    if (!adv) {
      const footBtns = Array.from(dock.querySelectorAll('[data-slot="question-footer-actions"] button'));
      if (footBtns.length) adv = footBtns[footBtns.length - 1];
    }
    const advLabelEl = dock.querySelector('[data-slot="question-advance-label"][data-active="true"]') ||
                       dock.querySelector('[data-slot="question-advance-label"]');
    const segs = Array.from(dock.querySelectorAll('[data-slot="question-progress-segment"]'));
    const activeIdx = segs.findIndex((s) => s.getAttribute('data-active') === 'true');
    question = {
      title: txt(slot('question-header-title'), 300),
      text: txt(slot('question-text'), 3000),
      hint: txt(slot('question-hint'), 1200),
      options,
      custom: options.some((o) => o.custom) || !!dock.querySelector('.question-custom-field'),
      multi: options.some((o) => o.type === 'checkbox'),
      advance: txt(advLabelEl, 60) || 'Valider',
      advanceEnabled: !!adv && adv.disabled !== true && adv.getAttribute('aria-disabled') !== 'true' && adv.getAttribute('data-disabled') !== 'true',
      progress: segs.length ? { active: activeIdx < 0 ? 0 : activeIdx, count: segs.length } : null
    };
  }

  const submit = document.querySelector('form[data-component="composer"] button[data-action="composer-submit"]');
  const subLabel = submit ? (submit.getAttribute('aria-label') || '').toLowerCase() : '';
  const subBusy = !!submit && (submit.getAttribute('aria-busy') === 'true' || /arr|stop|annul/.test(subLabel));
  const busy = (activeTab && activeTab.busy) || subBusy;
  const hasComposer = !!document.querySelector('form[data-component="composer"] [data-component="composer-editor"]');

  return JSON.stringify({
    ok: true,
    connected: true,
    sessions,
    activeId: activeTab ? activeTab.id : '',
    messages,
    question,
    busy,
    hasComposer
  });
})()
""";

    public static string SelectScript(string id) => """
(async () => {
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const id = __ID__;
  const findTab = () => Array.from(document.querySelectorAll('[data-titlebar-tab]')).find((el) => {
    const a = el.querySelector('a[data-slot="tab-link"], a[href]');
    const href = a ? (a.getAttribute('href') || '') : '';
    return href.indexOf('/session/' + id) >= 0;
  });
  let tab = findTab();
  if (!tab) return JSON.stringify({ ok: false, error: 'Session introuvable' });
  if (tab.getAttribute('data-active') !== 'true') {
    const link = tab.querySelector('a[data-slot="tab-link"], a[href]');
    if (link) link.click(); else tab.click();
    for (let i = 0; i < 60; i++) {
      await wait(100);
      tab = findTab();
      const ed = document.querySelector('form[data-component="composer"] [data-component="composer-editor"]');
      if (tab && tab.getAttribute('data-active') === 'true' && ed) break;
    }
  }
  await wait(150);
  tab = findTab();
  const ok = !!tab && tab.getAttribute('data-active') === 'true';
  return JSON.stringify({ ok, error: ok ? '' : 'Navigation impossible' });
})()
""".Replace("__ID__", Js(id));

    /// <summary>Vrai si la barre de saisie est prête à recevoir un texte.</summary>
    public const string ReadyScript = """
(() => {
  const form = document.querySelector('form[data-component="composer"]');
  const ed = form ? form.querySelector('[data-component="composer-editor"]') : null;
  if (!form || !ed) return 'missing';
  const btn = form.querySelector('button[data-action="composer-submit"]');
  if (btn) {
    const label = (btn.getAttribute('aria-label') || '').toLowerCase();
    if (btn.getAttribute('aria-busy') === 'true' || /arr|stop|annul/.test(label)) return 'busy';
  }
  const tab = Array.from(document.querySelectorAll('[data-titlebar-tab]')).find((el) => el.getAttribute('data-active') === 'true');
  if (tab && tab.getAttribute('data-status') === 'busy') return 'busy';
  return 'ready';
})()
""";

    public const string FocusEditorScript = """
(() => {
  const ed = document.querySelector('form[data-component="composer"] [data-component="composer-editor"]');
  if (!ed) return 'missing';
  ed.focus();
  try {
    const sel = window.getSelection();
    const range = document.createRange();
    range.selectNodeContents(ed);
    sel.removeAllRanges();
    sel.addRange(range);
  } catch (e) {}
  return 'ok';
})()
""";

    public const string EditorTextScript = """
(() => {
  const ed = document.querySelector('form[data-component="composer"] [data-component="composer-editor"]');
  return ed ? (ed.innerText || ed.textContent || '') : '';
})()
""";

    public static string InsertFallbackScript(string text) => """
(() => {
  const ed = document.querySelector('form[data-component="composer"] [data-component="composer-editor"]');
  if (!ed) return '';
  ed.focus();
  try {
    const sel = window.getSelection();
    const range = document.createRange();
    range.selectNodeContents(ed);
    sel.removeAllRanges();
    sel.addRange(range);
  } catch (e) {}
  try { document.execCommand('insertText', false, __TEXT__); } catch (e) {}
  return ed.innerText || ed.textContent || '';
})()
""".Replace("__TEXT__", Js(text));

    public const string ClearDraftScript = """
(() => {
  const ed = document.querySelector('form[data-component="composer"] [data-component="composer-editor"]');
  if (!ed) return 'missing';
  ed.focus();
  try {
    const sel = window.getSelection();
    const range = document.createRange();
    range.selectNodeContents(ed);
    sel.removeAllRanges();
    sel.addRange(range);
    document.execCommand('delete');
  } catch (e) {}
  return 'ok';
})()
""";

    public const string SubmitScript = """
(async () => {
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const form = document.querySelector('form[data-component="composer"]');
  if (!form) return 'missing';
  for (let i = 0; i < 35; i++) {
    const btn = form.querySelector('button[data-action="composer-submit"]');
    if (!btn) return 'missing';
    const label = (btn.getAttribute('aria-label') || '').toLowerCase();
    const busy = btn.getAttribute('aria-busy') === 'true' || /arr|stop|annul/.test(label);
    if (busy) return 'busy';
    if (btn.disabled !== true && btn.getAttribute('aria-disabled') !== 'true') {
      btn.click();
      await wait(240);
      return 'ok';
    }
    await wait(60);
  }
  return 'disabled';
})()
""";

    public const string StopScript = """
(async () => {
  const form = document.querySelector('form[data-component="composer"]');
  if (!form) return 'missing';
  const btn = form.querySelector('button[data-action="composer-submit"]');
  if (!btn) return 'missing';
  const label = (btn.getAttribute('aria-label') || '').toLowerCase();
  const busy = btn.getAttribute('aria-busy') === 'true' || /arr|stop|annul/.test(label);
  if (!busy) return 'idle';
  btn.click();
  await new Promise((r) => setTimeout(r, 250));
  return 'ok';
})()
""";

    public static string PickScript(int[] indexes)
    {
        var json = JsonSerializer.Serialize(indexes);
        return """
(async () => {
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const indices = __INDICES__;
  const dock = document.querySelector('[data-component="dock-prompt"][data-kind="question"]');
  if (!dock) return 'none';
  const opts = Array.from(dock.querySelectorAll('[data-slot="question-option"]'));

  const isPicked = (el) => el.getAttribute('data-picked') === 'true';

  const isMultiOption = (el) => {
    const box = el.querySelector('[data-slot="question-option-box"]');
    const t = (box && box.getAttribute('data-type')) || el.getAttribute('data-type') || '';
    if (t === 'checkbox') return true;
    if (t === 'radio') return false;
    const roleEl = el.querySelector('[role="checkbox"], [role="radio"]');
    if (roleEl) return roleEl.getAttribute('role') === 'checkbox';
    return !!el.querySelector('[role="checkbox"]');
  };
  const waitChanged = async (el, wasPicked) => {
    for (let k = 0; k < 12; k++) {
      if (isPicked(el) !== wasPicked) return true;
      await wait(80);
    }
    return false;
  };

  for (const i of indices) {
    const el = opts[i];
    if (!el) return 'noop';
    if (el.getAttribute('data-disabled') === 'true' || el.disabled === true) return 'noop';
    if (el.getAttribute('data-custom') === 'true') return 'noop';
    const wasPicked = isPicked(el);
    // Un choix unique (radio) deja coche ne peut pas etre decoche : on le laisse tel quel.
    if (wasPicked && !isMultiOption(el)) continue;

    // Selon la version d'OpenCode, le clic est capte par la ligne entiere ou
    // par un element interne : on essaie les deux et on attend que l'etat
    // data-picked change reellement (coche ou decoche) avant de repondre.
    const targets = [
      el,
      el.querySelector('[data-slot="question-option-main"]'),
      el.querySelector('[data-slot="question-option-box"]'),
      el.querySelector('[data-slot="question-option-check"]'),
    ].filter(Boolean);
    let changed = false;
    for (const target of targets) {
      try { target.click(); } catch (e) {}
      if (await waitChanged(el, wasPicked)) { changed = true; break; }
    }
    if (!changed) {
      try {
        el.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, view: window }));
      } catch (e) {}
      changed = await waitChanged(el, wasPicked);
    }
    if (!changed) return 'noop';
  }
  return 'ok';
})()
""".Replace("__INDICES__", json);
    }

    public static string FillCustomScript(string text)
    {
        return """
(async () => {
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const text = __TEXT__;
  const dock = document.querySelector('[data-component="dock-prompt"][data-kind="question"]');
  if (!dock) return 'none';
  const opt = dock.querySelector('[data-slot="question-option"][data-custom="true"]');
  if (!opt) return 'no-custom';
  let input = opt.querySelector('input[data-slot="text-input-v2-input"], textarea, input');
  if (!input) {
    const toggle = opt.querySelector('[data-slot="question-custom-toggle"]');
    if (toggle) { toggle.click(); await wait(200); }
    input = opt.querySelector('input, textarea');
  }
  if (!input) return 'no-input';
  input.focus();
  const proto = input.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
  const desc = Object.getOwnPropertyDescriptor(proto, 'value');
  if (desc && desc.set) desc.set.call(input, text); else input.value = text;
  input.dispatchEvent(new Event('input', { bubbles: true }));
  input.dispatchEvent(new Event('change', { bubbles: true }));
  await wait(200);
  if (opt.getAttribute('data-picked') !== 'true') {
    const box = opt.querySelector('[data-slot="question-option-box"]');
    if (box) box.click(); else opt.click();
    await wait(180);
  }
  if (opt.getAttribute('data-picked') !== 'true') {
    const toggle = opt.querySelector('[data-slot="question-custom-toggle"]');
    if (toggle) { toggle.click(); await wait(160); }
  }
  await wait(160);
  return opt.getAttribute('data-picked') === 'true' ? 'ok' : 'unpicked';
})()
""".Replace("__TEXT__", Js(text));
    }

    public const string AdvanceScript = """
(async () => {
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const dock = document.querySelector('[data-component="dock-prompt"][data-kind="question"]');
  if (!dock) return 'none';
  // Variante experimentale : [data-slot="question-advance"].
  // Variante classique : bouton de question-footer-actions qui contient
  // [data-slot="question-advance-labels"] (ou dernier bouton du pied).
  let adv = dock.querySelector('[data-slot="question-advance"]');
  if (!adv) {
    const labelsBtn = dock.querySelector('[data-slot="question-advance-labels"]');
    if (labelsBtn) adv = labelsBtn.closest('button');
  }
  if (!adv) {
    const footBtns = Array.from(dock.querySelectorAll('[data-slot="question-footer-actions"] button'));
    if (footBtns.length) adv = footBtns[footBtns.length - 1];
  }
  if (!adv) return 'no-advance';
  const btn = adv.tagName === 'BUTTON' ? adv : (adv.closest('button') || adv.querySelector('button') || adv);
  if (btn.disabled === true || btn.getAttribute('aria-disabled') === 'true' || btn.getAttribute('data-disabled') === 'true') return 'disabled';
  btn.click();
  await wait(420);
  return 'ok';
})()
""";

    /// <summary>
    /// Refuse (ferme) la question en attente : bouton « Refuser » de la
    /// variante classique (aria-keyshortcuts="Escape"), bouton dismiss de la
    /// variante expérimentale, sinon touche Échap sur le dock.
    /// </summary>
    public const string DismissScript = """
(async () => {
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const findDock = () => document.querySelector('[data-component="dock-prompt"][data-kind="question"]');
  const dock = findDock();
  if (!dock) return 'none';
  const isDisabled = (b) => !b || b.disabled === true || b.getAttribute('aria-disabled') === 'true' || b.getAttribute('data-disabled') === 'true';

  let btn = dock.querySelector('button[aria-keyshortcuts="Escape"]');
  if (!btn) btn = dock.querySelector('[data-slot="question-dismiss"]');
  if (!btn) btn = dock.querySelector('[data-action="question-dismiss"], [data-action="dismiss"]');
  if (!btn) {
    const foot = dock.querySelector('[data-slot="question-footer-actions"]');
    const scope = foot || dock;
    const btns = Array.from(scope.querySelectorAll('button')).filter((b) => {
      const txt = ((b.getAttribute('aria-label') || '') + ' ' + (b.textContent || '')).trim().toLowerCase();
      const cls = (b.getAttribute('class') || '').toLowerCase();
      return /refus|dismiss|annul|ignorer|rejet|passer|plus tard|later/.test(txt) || cls.indexOf('dismiss') >= 0;
    });
    if (btns.length) btn = btns[0];
  }
  if (!btn) {
    const foot = dock.querySelector('[data-slot="question-footer-actions"]');
    if (foot) {
      const fb = Array.from(foot.querySelectorAll('button'));
      if (fb.length >= 2) btn = fb[0];
    }
  }

  if (btn && !isDisabled(btn)) {
    try { btn.click(); } catch (e) {}
    for (let i = 0; i < 5; i++) {
      await wait(100);
      if (!findDock()) return 'ok';
    }
    return 'stuck';
  }

  // Repli : touche Echap sur le dock (le gestionnaire React l'ecoute en bulle).
  const cur = findDock() || dock;
  try {
    cur.dispatchEvent(new KeyboardEvent('keydown', {
      key: 'Escape', code: 'Escape', keyCode: 27, which: 27, bubbles: true, cancelable: true
    }));
    cur.dispatchEvent(new KeyboardEvent('keyup', {
      key: 'Escape', code: 'Escape', keyCode: 27, which: 27, bubbles: true, cancelable: true
    }));
  } catch (e) {}
  for (let i = 0; i < 5; i++) {
    await wait(100);
    if (!findDock()) return 'ok';
  }
  return btn ? 'stuck' : 'no-button';
})()
""";
}
