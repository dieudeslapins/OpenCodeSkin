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
            var resources = assembly.GetManifestResourceNames()
                .Where(r => r.StartsWith(Prefix, StringComparison.Ordinal) &&
                            r.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                .OrderBy(r => r, StringComparer.Ordinal)
                .ToArray();
            if (resources.Length == 0) return;

            // Empreinte du jeu embarqué : quand les GIF changent (nouvelle
            // version), les fichiers extraits sont rafraîchis. Entre deux
            // versions, un fichier modifié par l'utilisateur est conservé.
            var entries = new List<(string Resource, byte[] Bytes)>();
            using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(
                System.Security.Cryptography.HashAlgorithmName.SHA256);
            foreach (var resource in resources)
            {
                using var source = assembly.GetManifestResourceStream(resource);
                if (source is null) continue;
                using var buffer = new MemoryStream();
                source.CopyTo(buffer);
                var bytes = buffer.ToArray();
                hash.AppendData(System.Text.Encoding.UTF8.GetBytes(resource));
                hash.AppendData(bytes);
                entries.Add((resource, bytes));
            }

            var token = Convert.ToHexString(hash.GetHashAndReset());
            var stamp = Path.Combine(Folder, ".assets");
            var current = File.Exists(stamp) ? File.ReadAllText(stamp).Trim() : "";
            var refresh = !string.Equals(current, token, StringComparison.Ordinal);

            foreach (var (resource, bytes) in entries)
            {
                var path = Path.Combine(Folder, resource[Prefix.Length..]);
                if (!refresh && File.Exists(path)) continue;
                File.WriteAllBytes(path, bytes);
            }

            if (refresh) File.WriteAllText(stamp, token);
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
                if (pair is not null) map[name] = new { idle = pair.Idle, working = pair.Working };
            }
            if (map.Count == 0) return RemoveScript;
            assets = map;
        }
        else
        {
            var pair = Pair(all, character);
            if (pair is null) return RemoveScript;
            assets = new { idle = pair.Idle, working = pair.Working };
        }

        var key = Key(cfg);
        if (key == "off") return RemoveScript;

        // Propriétés déjà en minuscules : le script lit « idle » / « working ».
        var payload = JsonSerializer.Serialize(new { enabled = true, character, assets });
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
        // Le personnage est accroché au parent du composer : il repose sur le
        // haut de la barre de saisie (léger chevauchement) sans être rogné par
        // son overflow, et sans padding qui rétrécit le texte.
        "#ocx-chan{position:absolute;right:16px;bottom:calc(100% - 10px);z-index:30;" +
        "display:flex;align-items:flex-end;justify-content:flex-end;pointer-events:none;" +
        "width:192px;height:192px;transition:width .18s ease,height .18s ease;}" +
        "#ocx-chan>img{width:100%;height:100%;object-fit:contain;display:block;" +
        "pointer-events:auto;filter:drop-shadow(0 4px 10px rgba(0,0,0,.5));}" +
        "#ocx-chan>#ocx-chan-close{position:absolute;top:0;right:0;width:18px;height:18px;" +
        "padding:0;border:0;border-radius:50%;background:rgba(0,0,0,.6);color:#fff;" +
        "font:13px/18px system-ui,sans-serif;text-align:center;cursor:pointer;opacity:0;" +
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
    // BEAM est le même personnage que GLM (les GIF sont nommés « glm-chan »).
    if (t.includes('glm') || t.includes('zhipu') || t.includes('chatglm') || t.includes('beam')) return 'glm';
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
    if (!b) return false;
    const label = b.getAttribute('aria-label') || '';
    if (/arr[êe]t|stop|abort|cancel/i.test(label)) return true;
    if (/envoy|send|envoi/i.test(label)) return false;
    // Le sprite d'icônes contient toujours #opencode-v2-icon-stop : il faut
    // regarder l'icône réellement utilisée par le bouton d'envoi.
    const use = b.querySelector('use');
    const href = use ? (use.getAttribute('href') || use.getAttribute('xlink:href') || '') : '';
    return /stop/i.test(href);
  };

  let root = null;
  let img = null;

  const create = (host) => {
    const el = document.createElement('div');
    el.id = ROOT_ID;
    el.innerHTML = '<img alt=""><button id="ocx-chan-close" type="button" ' +
      'aria-label="Retirer le personnage" title="Retirer le personnage">\u00d7</button>';
    host.appendChild(el);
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
    // Accroche au parent du composer : le personnage peut dépasser au-dessus
    // de la barre sans être rogné par son overflow-clip.
    const host = form.parentElement || form;
    if (!root || !root.isConnected || root.parentElement !== host) create(host);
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

    // Ancienne version : un padding réservait la place dans l'éditeur.
    document.querySelectorAll('[data-ocx-chan-pad]').forEach((e) => {
      e.style.paddingRight = e.dataset.ocxChanPad || '';
      delete e.dataset.ocxChanPad;
    });

    const text = (editor.innerText || '').replace(/\s+$/, '');
    const lines = Math.max(1, text ? text.split('\n').length : 1);
    const size = Math.max(192, Math.min(288, Math.round(192 + (lines - 1) * 24)));
    root.style.width = size + 'px';
    root.style.height = size + 'px';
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
