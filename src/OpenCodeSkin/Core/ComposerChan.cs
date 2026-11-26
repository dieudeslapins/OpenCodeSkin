using System.IO;
using System.Reflection;
using System.Text.Json;

namespace OpenCodeSkin.Core;

/// <summary>Personnages animés disponibles dans la barre de saisie d'OpenCode.</summary>
public static class ChanCharacters
{
    public const string Auto = "auto";
    public const string None = "none";
    public const string DeepSeek = "deepseek";
    public const string Glm = "glm";
    public const string BigPickel = "bigpickel";

    public static readonly (string Value, string Label)[] All =
    {
        (Auto, "Automatique (suit le modèle)"),
        (DeepSeek, "DeepSeek"),
        (Glm, "GLM"),
        (BigPickel, "Big Pickel"),
        (None, "Aucun (désactivé)"),
    };

    public static string Normalize(string? value)
    {
        foreach (var (v, _) in All)
        {
            if (string.Equals(v, value, StringComparison.OrdinalIgnoreCase)) return v;
        }
        return Auto;
    }

    public static string Label(string value)
    {
        var normalized = Normalize(value);
        foreach (var (v, label) in All)
        {
            if (v == normalized) return label;
        }
        return All[0].Label;
    }
}

/// <summary>
/// GIF embarqués dans l'exécutable. Ils sont extraits dans
/// <c>%APPDATA%\OpenCodeSkin\chan</c> au premier lancement, puis lus en data URI.
/// </summary>
public static class ChanAssets
{
    private const string Prefix = "OpenCodeSkin.Assets.chan.";
    private static readonly object Gate = new();
    private static Dictionary<string, string>? _cache;

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "OpenCodeSkin", "chan");

    public static void EnsureInstalled()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var assembly = typeof(ChanAssets).Assembly;
            foreach (var resource in assembly.GetManifestResourceNames())
            {
                if (!resource.StartsWith(Prefix, StringComparison.Ordinal) ||
                    !resource.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var file = resource[Prefix.Length..];
                var path = Path.Combine(Folder, file);
                using var source = assembly.GetManifestResourceStream(resource);
                if (source is null) continue;
                // Un fichier déjà présent n'est jamais écrasé : tu peux remplacer
                // les GIF par les tiens dans %APPDATA%\OpenCodeSkin\chan.
                if (File.Exists(path)) continue;

                using var target = File.Create(path);
                source.CopyTo(target);
            }
        }
        catch
        {
            // Les personnages sont un bonus : une erreur d'écriture ne doit rien casser.
        }
    }

    /// <summary>Nom sans extension (« deepseek-chan-idle ») vers data URI.</summary>
    public static IReadOnlyDictionary<string, string> Load()
    {
        lock (Gate)
        {
            if (_cache is not null) return _cache;

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                EnsureInstalled();
                foreach (var path in Directory.EnumerateFiles(Folder, "*.gif"))
                {
                    var bytes = File.ReadAllBytes(path);
                    if (bytes.Length == 0) continue;
                    map[Path.GetFileNameWithoutExtension(path)] =
                        "data:image/gif;base64," + Convert.ToBase64String(bytes);
                }
            }
            catch
            {
                // Dossier absent ou illisible : le script désactivera le personnage.
            }

            _cache = map;
            return map;
        }
    }

    public static void Invalidate()
    {
        lock (Gate) _cache = null;
    }
}

/// <summary>
/// Construit le script injecté dans OpenCode qui affiche le personnage dans la
/// barre de saisie : état idle/working, personnage lié au modèle, taille adaptée
/// au nombre de lignes et bouton pour le retirer.
/// </summary>
public static class ComposerChan
{
    private sealed record GifPair(string Idle, string Working);

    // Le script lit « idle » / « working » : les propriétés doivent être en camelCase.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private const string RemoveScript =
        "(() => {" +
        "try{if(window.__ocxChan&&window.__ocxChan.dispose)window.__ocxChan.dispose();}catch(e){}" +
        "const r=document.getElementById('ocx-chan');if(r)r.remove();" +
        "const s=document.getElementById('ocx-chan-style');if(s)s.remove();" +
        "document.querySelectorAll('[data-ocx-chan-pad]').forEach(e=>{" +
        "e.style.paddingRight=e.dataset.ocxChanPad||'';delete e.dataset.ocxChanPad;});" +
        "window.__ocxChan=null;window.__ocxChanHidden=false;return 'off';})()";

    /// <summary>Vrai si le personnage doit être injecté pour cette configuration.</summary>
    public static bool IsEnabled(SkinConfig cfg)
        => cfg.ChanEnabled && ChanCharacters.Normalize(cfg.ChanCharacter) != ChanCharacters.None;

    /// <summary>Clé stable : change dès que le personnage ou ses images changent.</summary>
    public static string Key(SkinConfig cfg)
    {
        if (!IsEnabled(cfg)) return "off";
        var character = ChanCharacters.Normalize(cfg.ChanCharacter);
        var all = ChanAssets.Load();
        if (character == ChanCharacters.Auto)
        {
            var total = 0;
            var count = 0;
            foreach (var name in new[] { ChanCharacters.DeepSeek, ChanCharacters.Glm, ChanCharacters.BigPickel })
            {
                var pair = Pair(all, name);
                if (pair is null) continue;
                total += pair.Idle.Length + pair.Working.Length;
                count++;
            }
            return count == 0 ? "off" : "auto:" + total;
        }

        var forced = Pair(all, character);
        return forced is null ? "off" : character + ":" + forced.Idle.Length + ":" + forced.Working.Length;
    }

    public static string BuildScript(SkinConfig cfg)
    {
        if (!IsEnabled(cfg)) return RemoveScript;

        var character = ChanCharacters.Normalize(cfg.ChanCharacter);
        var all = ChanAssets.Load();

        object assets;
        if (character == ChanCharacters.Auto)
        {
            var map = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in new[] { ChanCharacters.DeepSeek, ChanCharacters.Glm, ChanCharacters.BigPickel })
            {
                var pair = Pair(all, name);
                if (pair is not null) map[name] = pair;
            }
            if (map.Count == 0) return RemoveScript;
            assets = map;
        }
        else
        {
            var pair = Pair(all, character);
            if (pair is null) return RemoveScript;
            assets = pair;
        }

        var key = Key(cfg);
        if (key == "off") return RemoveScript;

        var payload = JsonSerializer.Serialize(
            new { enabled = true, character, assets },
            JsonOptions);
        return ScriptTemplate
            .Replace("__KEY__", JsonSerializer.Serialize(key))
            .Replace("__PAYLOAD__", payload)
            .Replace("__CSS__", JsonSerializer.Serialize(Css));
    }

    private static GifPair? Pair(IReadOnlyDictionary<string, string> map, string name)
    {
        if (!map.TryGetValue(name + "-chan-idle", out var idle)) return null;
        if (!map.TryGetValue(name + "-chan-working", out var working)) return null;
        return new GifPair(idle, working);
    }

    private const string Css =
        "#ocx-chan{position:absolute;right:10px;top:2px;z-index:30;display:flex;" +
        "align-items:flex-start;justify-content:flex-end;pointer-events:none;" +
        "width:44px;height:44px;transition:width .18s ease,height .18s ease;}" +
        "#ocx-chan>img{width:100%;height:100%;object-fit:contain;display:block;" +
        "pointer-events:auto;filter:drop-shadow(0 3px 8px rgba(0,0,0,.45));}" +
        "#ocx-chan>#ocx-chan-close{position:absolute;top:0;right:0;width:16px;height:16px;" +
        "padding:0;border:0;border-radius:50%;background:rgba(0,0,0,.6);color:#fff;" +
        "font:12px/16px system-ui,sans-serif;text-align:center;cursor:pointer;opacity:0;" +
        "pointer-events:auto;transition:opacity .15s;z-index:1;}" +
        "#ocx-chan:hover>#ocx-chan-close{opacity:1;}";

    private const string ScriptTemplate = """
(() => {
  const KEY = __KEY__;
  const CFG = __PAYLOAD__;
  const CSS = __CSS__;
  const ROOT_ID = 'ocx-chan';
  const STYLE_ID = 'ocx-chan-style';

  const cleanup = () => {
    try { if (window.__ocxChan && window.__ocxChan.dispose) window.__ocxChan.dispose(); } catch (e) {}
    const r = document.getElementById(ROOT_ID); if (r) r.remove();
    const s = document.getElementById(STYLE_ID); if (s) s.remove();
    document.querySelectorAll('[data-ocx-chan-pad]').forEach((e) => {
      e.style.paddingRight = e.dataset.ocxChanPad || '';
      delete e.dataset.ocxChanPad;
    });
    window.__ocxChan = null;
  };

  const prev = window.__ocxChan;
  if (prev && prev.key === KEY) { prev.ensure(); return 'cached'; }

  cleanup();
  window.__ocxChanHidden = false;
  if (!CFG || !CFG.enabled) return 'off';

  const head = document.head || document.documentElement;
  let style = document.getElementById(STYLE_ID);
  if (!style) { style = document.createElement('style'); style.id = STYLE_ID; head.appendChild(style); }
  style.textContent = CSS;

  const composer = () => document.querySelector('form[data-component="composer"]');

  const modelText = () => {
    const m = document.querySelector('button[data-action="composer-model"]');
    const agent = [...document.querySelectorAll('form[data-component="composer"] button')]
      .find((b) => !b.getAttribute('data-action') && /agent/i.test(b.getAttribute('aria-label') || ''));
    return ((m && m.innerText) || '') + ' ' + ((agent && agent.innerText) || '');
  };

  const pick = (text) => {
    if (CFG.character !== 'auto') return CFG.character;
    const t = (text || '').toLowerCase();
    if (t.includes('glm') || t.includes('zhipu') || t.includes('chatglm')) return 'glm';
    if (t.includes('pickel') || t.includes('pickle')) return 'bigpickel';
    return 'deepseek';
  };

  const assetsFor = (name) => {
    const a = CFG.assets;
    if (!a) return null;
    if (a.idle) return a;
    return a[name] || null;
  };

  const isWorking = () => {
    const b = document.querySelector('button[data-action="composer-submit"]');
    const label = b ? (b.getAttribute('aria-label') || '') : '';
    if (/arr[êe]t|stop|abort|cancel/i.test(label)) return true;
    return !!document.getElementById('opencode-v2-icon-stop');
  };

  let root = null;
  let img = null;

  const create = (form) => {
    const el = document.createElement('div');
    el.id = ROOT_ID;
    el.innerHTML = '<img alt=""><button id="ocx-chan-close" type="button" ' +
      'aria-label="Retirer le personnage" title="Retirer le personnage">\u00d7</button>';
    form.appendChild(el);
    el.querySelector('#ocx-chan-close').addEventListener('click', (e) => {
      e.preventDefault();
      e.stopPropagation();
      window.__ocxChanHidden = true;
      el.style.display = 'none';
    });
    root = el;
    img = el.querySelector('img');
  };

  const render = () => {
    const form = composer();
    if (!form) { if (root && root.isConnected) root.remove(); return; }
    if (!root || !root.isConnected || root.parentElement !== form) create(form);
    if (window.__ocxChanHidden) { root.style.display = 'none'; return; }
    root.style.display = 'flex';

    const name = pick(modelText());
    const set = assetsFor(name);
    if (!set) { root.style.display = 'none'; return; }

    const src = isWorking() ? set.working : set.idle;
    if (img && img.getAttribute('src') !== src) img.setAttribute('src', src);

    const editor = form.querySelector('[data-component="composer-editor"]') ||
                   form.querySelector('[data-component="composer-scroll"]');
    if (!editor) return;

    const text = (editor.innerText || '').replace(/\s+$/, '');
    const lines = Math.max(1, text ? text.split('\n').length : 1);
    const lineH = parseFloat(getComputedStyle(editor).lineHeight) || 20;
    const size = Math.max(44, Math.min(160, Math.round(24 + lineH * lines)));
    root.style.width = size + 'px';
    root.style.height = size + 'px';

    if (editor.dataset.ocxChanPad === undefined) {
      editor.dataset.ocxChanPad = editor.style.paddingRight || '';
    }
    const pad = Math.round(size * 0.85) + 6;
    if (editor.style.paddingRight !== pad + 'px') editor.style.paddingRight = pad + 'px';
  };

  let raf = 0;
  const schedule = () => {
    if (raf) return;
    raf = requestAnimationFrame(() => { raf = 0; try { render(); } catch (e) {} });
  };

  const mo = new MutationObserver(schedule);
  try {
    mo.observe(document.body || document.documentElement, {
      childList: true, subtree: true, attributes: true, attributeFilter: ['aria-label']
    });
  } catch (e) {}

  const timer = setInterval(() => { try { render(); } catch (e) {} }, 250);

  window.__ocxChan = {
    key: KEY,
    ensure: schedule,
    dispose: () => {
      clearInterval(timer);
      try { mo.disconnect(); } catch (e) {}
      if (raf) cancelAnimationFrame(raf);
    }
  };

  render();
  return 'ok';
})()
""";
}
