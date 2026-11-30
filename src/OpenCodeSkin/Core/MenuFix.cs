namespace OpenCodeSkin.Core;

/// <summary>
/// Corrige l'empilement des sous-menus du menu hamburger d'OpenCode. Kobalte
/// laisse parfois le volet précédent ouvert quand la souris passe sur un autre
/// onglet (Fichier, Édition, Affichage…) : les volets se superposent. Le script
/// ne garde qu'un seul volet visible par menu et remet au premier plan celui qui
/// vient d'être survolé.
/// </summary>
public static class MenuFix
{
    public const string Key = "menu-v1";

    public const string Script = """
(() => {
  const KEY = 'menu-v1';
  const STYLE_ID = 'ocx-menu-fix-style';
  const prev = window.__ocxMenuFix;
  if (prev && prev.key === KEY) { try { prev.ensure(); } catch (e) {} return 'cached'; }
  if (prev && prev.dispose) { try { prev.dispose(); } catch (e) {} }
  window.__ocxMenuFix = null;

  const head = document.head || document.documentElement;
  if (!document.getElementById(STYLE_ID)) {
    const style = document.createElement('style');
    style.id = STYLE_ID;
    style.textContent = '[data-ocx-sub-stale]{visibility:hidden!important;pointer-events:none!important}';
    head.appendChild(style);
  }

  // Panneau (positionneur popper) associé à un déclencheur de sous-menu.
  const panelOf = (trig) => {
    const id = trig.getAttribute('aria-controls');
    if (!id) return null;
    const panel = document.getElementById(id);
    if (!panel) return null;
    return panel.closest('[data-popper-positioner]') || panel;
  };
  const triggers = () => [...document.querySelectorAll('[id*="-sub-trigger-"]')];

  // Ordre d'ouverture : le dernier ouvert gagne.
  let seq = 0;
  const touch = (trig) => { trig.setAttribute('data-ocx-sub-seq', String(++seq)); };
  const order = (trig) => {
    const value = parseInt(trig.getAttribute('data-ocx-sub-seq') || '0', 10);
    return Number.isFinite(value) ? value : 0;
  };

  // Un seul volet visible par menu : les autres sont masqués.
  const apply = () => {
    const groups = new Map();
    for (const trig of triggers()) {
      if (trig.getAttribute('aria-expanded') !== 'true') continue;
      if (!panelOf(trig)) continue;
      const menu = trig.closest('[role="menu"]') || document.body;
      if (!groups.has(menu)) groups.set(menu, []);
      groups.get(menu).push(trig);
    }
    for (const list of groups.values()) {
      let best = list[0];
      for (const trig of list) if (order(trig) >= order(best)) best = trig;
      for (const trig of list) {
        const panel = panelOf(trig);
        if (!panel) continue;
        if (trig === best) panel.removeAttribute('data-ocx-sub-stale');
        else panel.setAttribute('data-ocx-sub-stale', '');
      }
    }
  };

  let timer = 0;
  const schedule = () => {
    if (timer) return;
    timer = setTimeout(() => { timer = 0; try { apply(); } catch (e) {} }, 16);
  };

  // Survoler un volet déjà ouvert le remet au premier plan : Kobalte le croit
  // ouvert et ne redéclenche donc pas son ouverture.
  const onOver = (event) => {
    const target = event.target;
    const trig = target && target.closest ? target.closest('[id*="-sub-trigger-"]') : null;
    if (!trig) return;
    if (trig.getAttribute('aria-expanded') !== 'true' || !panelOf(trig)) return;
    touch(trig);
    schedule();
  };

  const observer = new MutationObserver((records) => {
    let dirty = false;
    for (const record of records) {
      if (record.type === 'attributes') {
        const trig = record.target;
        if (trig && trig.id && trig.id.includes('-sub-trigger-') &&
            trig.getAttribute('aria-expanded') === 'true' && record.oldValue !== 'true') {
          touch(trig);
          dirty = true;
        }
        continue;
      }
      // Le panneau arrive après aria-expanded : il faut réappliquer.
      for (const node of record.addedNodes) {
        if (!(node instanceof Element)) continue;
        if ((node.matches && node.matches('[data-component="menu-v2-content"]')) ||
            (node.querySelector && node.querySelector('[data-component="menu-v2-content"]'))) {
          dirty = true;
        }
      }
    }
    if (dirty) schedule();
  });
  try {
    observer.observe(document.body || document.documentElement, {
      childList: true,
      subtree: true,
      attributes: true,
      attributeOldValue: true,
      attributeFilter: ['aria-expanded']
    });
  } catch (e) {}

  // Volets déjà ouverts à l'installation : l'ordre du DOM départage.
  for (const trig of triggers()) {
    if (trig.getAttribute('aria-expanded') === 'true') touch(trig);
  }

  document.addEventListener('pointerover', onOver, true);

  window.__ocxMenuFix = {
    key: KEY,
    ensure: schedule,
    dispose: () => {
      try { observer.disconnect(); } catch (e) {}
      document.removeEventListener('pointerover', onOver, true);
      if (timer) clearTimeout(timer);
      const style = document.getElementById(STYLE_ID);
      if (style) style.remove();
      document.querySelectorAll('[data-ocx-sub-stale]').forEach((el) => el.removeAttribute('data-ocx-sub-stale'));
      document.querySelectorAll('[data-ocx-sub-seq]').forEach((el) => el.removeAttribute('data-ocx-sub-seq'));
    }
  };

  apply();
  return 'ok';
})()
""";
}
