using System.Text.Json;

namespace OpenCodeSkin.Core;

/// <summary>
/// Couche vidéo du fond d'écran. La vidéo est lue depuis le petit serveur local
/// (<see cref="WallpaperMediaServer"/>) par un élément &lt;video&gt; fixé derrière
/// l'interface. Deux éléments alternent pour un fondu enchaîné entre deux vidéos.
/// </summary>
public static class WallpaperVideo
{
    public static string Key(string? url, string effect, int ms, string scrim, double blur)
    {
        if (string.IsNullOrWhiteSpace(url)) return "off";
        var duration = string.Equals(effect, WallpaperTransitions.Cut, StringComparison.Ordinal)
            ? 0
            : Math.Clamp(ms, 0, 8000);
        return url + ":" + effect + ":" + duration + ":" + scrim + ":"
               + blur.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string BuildScript(string? url, string effect, int ms, string scrim, double blur)
    {
        var duration = string.Equals(effect, WallpaperTransitions.Cut, StringComparison.Ordinal)
            ? 0
            : Math.Clamp(ms, 0, 8000);

        var payload = JsonSerializer.Serialize(new
        {
            url = string.IsNullOrWhiteSpace(url) ? null : url,
            effect,
            ms = duration,
            scrim,
            blur = Math.Clamp(blur, 0, 40),
        });

        return ScriptTemplate
            .Replace("__KEY__", JsonSerializer.Serialize(Key(url, effect, ms, scrim, blur)))
            .Replace("__PAYLOAD__", payload)
            .Replace("__CSS__", JsonSerializer.Serialize(Css));
    }

    private const string Css =
        "#ocx-wall-video{position:fixed;inset:0;z-index:-1;pointer-events:none;overflow:hidden;}" +
        "#ocx-wall-video>video{position:absolute;inset:0;width:100%;height:100%;" +
        "object-fit:fill;opacity:0;background:transparent;will-change:opacity,transform;}" +
        "#ocx-wall-video>.ocx-wall-scrim{position:absolute;inset:0;pointer-events:none;}";

    private const string ScriptTemplate = """
(() => {
  const KEY = __KEY__;
  const CFG = __PAYLOAD__;
  const CSS = __CSS__;
  const HOST_ID = 'ocx-wall-video';
  const STYLE_ID = 'ocx-wall-video-style';

  const prev = window.__ocxWallVideo;
  if (prev && prev.key === KEY) return 'cached';

  const state = window.__ocxWallVideoState ||
    (window.__ocxWallVideoState = { active: 0, url: null, token: 0 });

  const head = document.head || document.documentElement;
  let style = document.getElementById(STYLE_ID);
  const ms = Math.max(0, CFG.ms || 0);

  if (!CFG.url) {
    state.token++;
    if (style) style.remove();
    const host = document.getElementById(HOST_ID);
    if (host) {
      host.querySelectorAll('video').forEach((v) => {
        v.style.transition = 'opacity ' + ms + 'ms ease';
        v.style.opacity = '0';
      });
      const token = state.token;
      setTimeout(() => {
        if (state.token === token) { try { host.remove(); } catch (e) {} }
      }, ms + 80);
    }
    state.url = null;
    window.__ocxWallVideo = null;
    return 'off';
  }

  state.token++;
  if (!style) {
    style = document.createElement('style');
    style.id = STYLE_ID;
    head.appendChild(style);
  }
  if (style.textContent !== CSS) style.textContent = CSS;

  let host = document.getElementById(HOST_ID);
  if (!host) {
    host = document.createElement('div');
    host.id = HOST_ID;
    for (let i = 0; i < 2; i++) {
      const v = document.createElement('video');
      v.muted = true;
      v.defaultMuted = true;
      v.loop = true;
      v.autoplay = true;
      v.setAttribute('muted', '');
      v.setAttribute('playsinline', '');
      v.setAttribute('webkit-playsinline', '');
      v.preload = 'auto';
      v.style.opacity = '0';
      host.appendChild(v);
    }
    const scrim = document.createElement('div');
    scrim.className = 'ocx-wall-scrim';
    host.appendChild(scrim);
    (document.body || document.documentElement).appendChild(host);
    state.active = 0;
    state.url = null;
  }

  // Voile de lisibilité et flou appliqués à la couche vidéo elle-même : ils
  // restent corrects même quand aucune image ne sert de poster.
  const blur = Math.max(0, CFG.blur || 0);
  host.style.inset = blur > 0 ? (-2 * blur) + 'px' : '0';
  host.style.filter = blur > 0 ? 'blur(' + blur + 'px)' : 'none';
  const scrimEl = host.querySelector('.ocx-wall-scrim');
  if (scrimEl) scrimEl.style.background = CFG.scrim || 'transparent';

  const videos = host.querySelectorAll('video');
  const active = videos[state.active];
  if (state.url === CFG.url && active && active.getAttribute('src') === CFG.url) {
    window.__ocxWallVideo = { key: KEY, dispose: () => {} };
    return 'ok';
  }

  const oldIndex = state.active;
  const newIndex = 1 - oldIndex;
  const oldV = videos[oldIndex];
  const newV = videos[newIndex];

  newV.pause();
  newV.style.transition = 'none';
  newV.style.opacity = '0';
  newV.style.transform = CFG.effect === 'zoom'
    ? 'scale(1.16)'
    : (CFG.effect === 'slide' ? 'translateX(60%)' : 'none');
  newV.src = CFG.url;
  newV.load();

  let started = false;
  const start = () => {
    if (started) return;
    started = true;
    try { newV.currentTime = 0; } catch (e) {}
    newV.play().catch(() => {});
    void newV.offsetWidth;
    newV.style.transition = 'opacity ' + ms + 'ms ease, transform ' + ms + 'ms ease';
    newV.style.opacity = '1';
    newV.style.transform = 'none';
    if (oldV && oldV !== newV && oldV.getAttribute('src')) {
      oldV.style.transition = 'opacity ' + ms + 'ms ease, transform ' + ms + 'ms ease';
      oldV.style.opacity = '0';
      setTimeout(() => {
        try { oldV.pause(); oldV.removeAttribute('src'); oldV.load(); } catch (e) {}
      }, ms + 100);
    }
    state.active = newIndex;
    state.url = CFG.url;
  };

  newV.addEventListener('canplay', start, { once: true });
  newV.addEventListener('loadeddata', start, { once: true });
  newV.addEventListener('error', () => {
    // Format non décodable par Chromium : on laisse l'image de fond visible.
    try { newV.removeAttribute('src'); newV.load(); } catch (e) {}
  }, { once: true });

  window.__ocxWallVideo = { key: KEY, dispose: () => {} };
  return 'ok';
})()
""";
}
