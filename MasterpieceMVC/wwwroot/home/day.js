/* A day with RAFIQ, all of it moved by the scroll: scrolling moves the sun across the sky behind the room and into night (the sky is drawn by Views/Home/_DaySky.cshtml).
   Three moments appear on the way, and at night the baby from the top of the page comes back, sleepy. */
(() => {
'use strict';
const section = document.querySelector('#parents.dy-story'); if (!section) return;
const $ = s => section.querySelector(s);
const stage = $('.dy-stage'), warm = $('.dy-warm'), night = $('.dy-night'), end = $('.dy-end'), babyBox = $('.dy-baby'), photo = $('.dy-photo'), video = $('video');
const moments = [...section.querySelectorAll('.dy-moment')];
const clamp = (n, a = 0, b = 1) => Math.max(a, Math.min(b, n)), smooth = n => { n = clamp(n); return n * n * (3 - 2 * n); };
const band = (p, a, b, f = .05) => smooth((p - a) / f) * (1 - smooth((p - b) / f));
if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;

/* The sky. Returns null when the browser cannot draw it, then two plain colours take its place. */
function makeSky(canvas) {
  const g = canvas.getContext('webgl', { antialias: false }); if (!g) return null;
  const program = id => {
    const p = g.createProgram();
    for (const [type, code] of [[g.VERTEX_SHADER, 'attribute vec2 a;void main(){gl_Position=vec4(a,0,1);}'], [g.FRAGMENT_SHADER, document.getElementById(id).textContent]]) {
      const s = g.createShader(type); g.shaderSource(s, code); g.compileShader(s); g.attachShader(p, s);
    }
    g.bindAttribLocation(p, 0, 'a'); g.linkProgram(p);
    return g.getProgramParameter(p, g.LINK_STATUS) ? { p, at: n => g.getUniformLocation(p, n) } : null;
  };
  const light = program('dySkyLight'), sky = program('dySky'); if (!light || !sky) return null;
  g.bindBuffer(g.ARRAY_BUFFER, g.createBuffer()); g.bufferData(g.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), g.STATIC_DRAW);
  g.enableVertexAttribArray(0); g.vertexAttribPointer(0, 2, g.FLOAT, false, 0, 0);
  const LW = 160, LH = 96, air = g.createTexture(), box = g.createFramebuffer();
  g.bindTexture(g.TEXTURE_2D, air); g.texImage2D(g.TEXTURE_2D, 0, g.RGBA, LW, LH, 0, g.RGBA, g.UNSIGNED_BYTE, null);
  for (const [k, v] of [[g.TEXTURE_MIN_FILTER, g.LINEAR], [g.TEXTURE_MAG_FILTER, g.LINEAR], [g.TEXTURE_WRAP_S, g.CLAMP_TO_EDGE], [g.TEXTURE_WRAP_T, g.CLAMP_TO_EDGE]]) g.texParameteri(g.TEXTURE_2D, k, v);
  g.bindFramebuffer(g.FRAMEBUFFER, box); g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, air, 0);
  const l = Object.fromEntries(['R', 'Q', 'P', 'F'].map(n => [n, light.at(n)])), u = Object.fromEntries(['R', 'T', 'P', 'M', 'F', 'C', 'O', 'D'].map(n => [n, sky.at(n)]));
  return (scale, time, p, mirror, floor, opacity) => {
    const W = stage.clientWidth, H = stage.clientHeight, w = Math.round(W * scale), h = Math.round(H * scale);
    if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
    g.bindFramebuffer(g.FRAMEBUFFER, box); g.viewport(0, 0, LW, LH); g.useProgram(light.p);
    g.uniform2f(l.R, w, h); g.uniform2f(l.Q, LW, LH); g.uniform1f(l.P, p); g.uniform1f(l.F, floor); g.drawArrays(g.TRIANGLES, 0, 3);
    g.bindFramebuffer(g.FRAMEBUFFER, null); g.viewport(0, 0, w, h); g.useProgram(sky.p);
    g.uniform2f(u.R, w, h); g.uniform1f(u.T, time); g.uniform1f(u.P, p); g.uniform1f(u.M, mirror); g.uniform1f(u.F, floor); g.uniform1f(u.C, 100 / H); g.uniform1f(u.O, opacity);
    g.uniform1f(u.D, document.documentElement.dataset.mode === 'dark' ? 1 : 0);
    g.drawArrays(g.TRIANGLES, 0, 3);
  };
}
let sky, live = $('.dy-live'), scale = .75, slow = 0;
const flat = () => { sky = null; section.classList.add('is-flat'); };
live.addEventListener('webglcontextlost', flat);

let raf = 0, active = false, last = 0, now = 0, fig = null, blinkAt = 3, p = null, movedAt = -9;
function frame(t) {
  raf = 0; if (!active || document.hidden) { last = 0; p = null; video.pause(); return; }
  if (sky === undefined && !(sky = makeSky(live))) flat();
  const gap = last ? t - last : 16, dt = Math.min(.05, gap / 1000); last = t; now += dt;
  if (gap > 26 && gap < 200) { if (++slow > 24 && scale > .4) { scale -= .1; slow = 0; } } else if (slow) slow -= .5;   // slower computers get a softer sky, not a jumpy one
  const at = -section.getBoundingClientRect().top / Math.max(1, section.offsetHeight - stage.offsetHeight);
  p = p === null || Math.abs(at - p) > .6 ? at : p + (at - p) * (1 - Math.exp(-Math.min(.1, gap / 1000) * 14));         // the scroll, with the jumps of a mouse wheel rounded off
  const ar = document.documentElement.lang === 'ar', way = ar ? -1 : 1;
  const shown = smooth((at + .09) / .11) * (1 - smooth((at - .92) / .08));                                             // the light comes up in the room, and morning returns as you leave
  const n = smooth((p - .61) / .05) * smooth(shown * 1.8 - .5);
  if (sky) { if (shown > 0 || live.dataset.on) sky(scale, now, clamp(p), way, parseFloat(getComputedStyle(stage).getPropertyValue('--floor')) / 100 || .3, shown); live.dataset.on = shown > 0 ? '1' : ''; }
  else { warm.style.opacity = String(shown * (1 - n)); night.style.opacity = String(n); }
  section.style.setProperty('--n', n.toFixed(3)); section.style.setProperty('--day', shown.toFixed(3)); section.classList.toggle('is-night', n > .5);
  const show = [band(p, .03, .24), band(p, .34, .53), band(p, .72, 1.4)];
  moments.forEach((m, i) => {
    const o = show[i]; m.style.opacity = String(o); m.classList.toggle('is-on', o > .6); m.inert = o < .6;
    m.querySelector('.dy-card').style.translate = `0 ${((1 - o) * 26).toFixed(1)}px`;
  });
  photo.style.translate = `0 ${((1 - show[1]) * -60).toFixed(1)}px`; photo.style.rotate = `${(way * (1 - show[1]) * -10 + Math.sin(p * 40) * 1.6).toFixed(2)}deg`;
  const moving = Math.abs(at - p) > .0004; if (moving) movedAt = now;                                                   // the children in the photo play while the page moves
  if (show[1] > .05 && now - movedAt < .25) { if (video.paused) video.play().catch(() => {}); } else if (!video.paused) video.pause();
  const fin = smooth((p - .8) / .06); end.style.opacity = String(fin); end.classList.toggle('is-on', fin > .6); end.inert = fin < .6;
  if (fig && show[2] > .01) {
    // sleepy: as you scroll he rocks from side to side, his eyes close and his head drops
    const doze = smooth((p - .76) / .2), rock = Math.sin((p - .72) * 42) * (1 - doze * .35);
    let blink = .25 + doze * .75; const b = now - blinkAt;
    if (doze < .6 && b > 0) blink = Math.max(blink, b < .1 ? 1 : 0); if (b > 4) blinkAt = now + 2 + (now * 7 % 3);
    section.style.setProperty('--z', (Math.max(0, p - .7) * 22).toFixed(3));
    const breath = .5 + .5 * Math.sin(now * 1.3);
    fig.draw({ roll: way * doze * .12 + rock * .1, gazeX: 0, gazeY: 2 + doze * 2, blink, hair: -rock * .5, breath, laugh: 0,
      bodyX: 0, bodyY: doze * 3, bodyRoll: rock * .035, squash: doze * .01, arm: -.95, hand: 0, phase: 0, gait: 0, dir: 1, headX: way * doze * 6 + rock * 12, headY: doze * 10 });
  }
  raf = requestAnimationFrame(frame);
}
const run = () => { if (!raf && active) raf = requestAnimationFrame(frame); };
new IntersectionObserver(e => { active = e[0].isIntersecting; if (!active) section.classList.remove('is-night'); run(); }, { rootMargin: '30% 0px' }).observe(section);
document.addEventListener('visibilitychange', () => { last = 0; run(); });
addEventListener('resize', () => fig && fig.resize(), { passive: true });
end.inert = true;
if (window.RafiqBaby) {
  const f = new window.RafiqBaby.Figure(babyBox.querySelector('canvas'), 'rest', '/home/assets/hero/rig/');
  f.load().then(() => { f.resize(); fig = f; }).catch(() => babyBox.classList.add('is-still'));
} else babyBox.classList.add('is-still');
})();
