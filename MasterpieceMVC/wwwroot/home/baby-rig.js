/* The RAFIQ baby as a jointed figure instead of swapped pictures.
   Each pose (resting, waving, crawling) is cut into layers: body with head, and separate arms and legs (assets/hero/rig).
   Every frame bends a mesh under those layers with WebGL, so the head tilts from the neck, the eyes look and blink,
   the chest breathes, the arm waves, and in the crawl each hand and knee is lifted, moved and planted.
   Coordinates are pixels of the original 1122 x 1402 drawings. hero.js decides what the baby does. */
(() => {
'use strict';
const VIEW = [-70, -60, 1192, 1402];             // drawn area: the picture plus room for moving hands
const GRID = 22;                                 // mesh step in picture pixels
const clamp = (v, a = 0, b = 1) => Math.max(a, Math.min(b, v));
const step = (a, b, v) => { v = clamp((v - a) / (b - a)); return v * v * (3 - 2 * v); };

const POSES = {
  // Resting: both hands down. Moved 40,26 so he sits on the same spot as the waving drawing.
  rest: {
    layers: [{ src: '../sit-front-cutout.png', box: [40, 26, 1162, 1428], part: 'body' }],
    head: { px: 608, py: 800, chin: 768 },
    eyes: [479, 541, 72, 64, 718, 515, 72, 64], mouth: [613, 668], hair: [600, 190], base: 1318, mid: 614,
    shadows: [[614, 1300, 400, 40, .34], [400, 1318, 130, 17, .4], [810, 1322, 130, 17, .4]]
  },
  sit: {
    layers: [{ src: 'sit-arm', box: [60, 560, 420, 970], part: 'arm' }, { src: 'sit-body', box: [0, 0, 1122, 1402], part: 'body' }],
    head: { px: 600, py: 790, chin: 756 },
    eyes: [466, 520, 64, 59, 705, 486, 66, 60], mouth: [605, 640], hair: [545, 190], base: 1318, mid: 610,
    shadows: [[610, 1300, 400, 40, .34], [395, 1318, 130, 17, .4], [785, 1318, 130, 17, .4]]
  },
  crawl: {
    layers: [
      { src: 'crawl-leg-l', box: [50, 930, 460, 1250], part: 'legL', from: 975, to: 1165 },
      { src: 'crawl-leg-r', box: [530, 1010, 810, 1250], part: 'legR', from: 1060, to: 1190 },
      { src: 'crawl-body', box: [0, 0, 1122, 1402], part: 'body' },
      { src: 'crawl-arm-l', box: [330, 920, 650, 1345], part: 'armL', from: 985, to: 1235 },
      { src: 'crawl-arm-r', box: [750, 920, 1090, 1345], part: 'armR', from: 1000, to: 1235 }
    ],
    head: { px: 620, py: 836, chin: 804 },
    eyes: [466, 540, 71, 63, 731, 510, 71, 65], mouth: [609, 680], hair: [580, 190], base: 1318, mid: 600,
    shadows: [[560, 1240, 430, 44, .26]]
  }
};
// Diagonal crawl: a hand and the opposite knee move almost together. reach = picture pixels each side of rest.
const LIMBS = {
  armL: { phase: 0, reach: 46, lift: 52, shadow: [490, 1308, 135, 17] }, armR: { phase: .5, reach: 46, lift: 52, shadow: [905, 1304, 145, 17] },
  legR: { phase: .08, reach: 34, lift: 16, shadow: [700, 1222, 110, 13] }, legL: { phase: .58, reach: 34, lift: 16, shadow: [215, 1212, 160, 13] }
};
const SWING = .4;                                // share of a cycle a limb spends in the air
const STRIDE = 2 * LIMBS.armL.reach / (1 - SWING);   // distance covered per cycle, so planted hands do not slide

const VERT = `attribute vec2 a_pos, a_tex; varying vec2 v_p; uniform vec4 u_view;
void main(){ v_p = a_tex; vec2 n = (a_pos - u_view.xy) / (u_view.zw - u_view.xy); gl_Position = vec4(n.x*2.-1., 1.-n.y*2., 0., 1.); }`;
const FRAG = `precision highp float; varying vec2 v_p; uniform sampler2D u_img; uniform vec4 u_box, u_eyeA, u_eyeB;
uniform vec2 u_gaze; uniform float u_blink, u_face, u_shadow;
vec4 pic(vec2 p){ return texture2D(u_img, (p - u_box.xy) / (u_box.zw - u_box.xy)); }
vec2 look(vec2 p, vec4 e){ vec2 d = (p - e.xy) / e.zw; return p - u_gaze * (1. - smoothstep(.2, .92, dot(d, d))); }
vec4 lid(vec4 c, vec2 p, vec4 e){
  vec2 r = e.zw * vec2(1.13, 1.17), d = (p - e.xy) / r; float inside = 1. - dot(d, d);
  if (inside <= 0. || u_blink < .02) return c;
  float edge = sqrt(1. - d.x * d.x) * mix(-1., .72, u_blink);
  vec3 skin = mix(pic(vec2(p.x, e.y - r.y * 1.25)).rgb, pic(vec2(p.x, e.y + r.y * 1.25)).rgb, smoothstep(-.9, 1., d.y)) * (1. - .05 * (1. - d.x * d.x));
  float cover = (1. - smoothstep(edge - .02, edge + .02, d.y)) * smoothstep(0., .2, inside);
  float lash = (1. - smoothstep(.03, .10, abs(d.y - edge))) * smoothstep(0., .10, inside);
  c.rgb = mix(c.rgb, skin, cover); c.rgb = mix(c.rgb, vec3(.17, .09, .06), lash * smoothstep(.02, .3, u_blink));
  return c;
}
void main(){
  if (u_shadow > 0.) { vec2 d = (v_p - u_box.xy) / u_box.zw; float a = 1. - smoothstep(0., 1., length(d)); gl_FragColor = vec4(vec3(.24, .15, .10) * a * u_shadow, a * u_shadow); return; }
  if (u_face < .5) { gl_FragColor = pic(v_p); return; }
  vec4 c = pic(look(look(v_p, u_eyeA), u_eyeB));
  gl_FragColor = lid(lid(c, v_p, u_eyeA), v_p, u_eyeB);
}`;

function program(gl) {
  const p = gl.createProgram();
  for (const [type, src] of [[gl.VERTEX_SHADER, VERT], [gl.FRAGMENT_SHADER, FRAG]]) {
    const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s);
    if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(s));
    gl.attachShader(p, s);
  }
  gl.bindAttribLocation(p, 0, 'a_pos'); gl.bindAttribLocation(p, 1, 'a_tex'); gl.linkProgram(p);
  if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw Error('link');
  return p;
}

class Figure {
  constructor(canvas, name, base) { this.canvas = canvas; this.pose = POSES[name]; this.name = name; this.base = base; }

  async load() {
    this.images = await Promise.all(this.pose.layers.map(async l => { const i = new Image(); i.src = this.base + (l.src.includes('.png') ? l.src : l.src + '.webp'); await i.decode(); return i; }));
    this.setup();
    this.canvas.addEventListener('webglcontextlost', e => { e.preventDefault(); this.gl = null; });
    this.canvas.addEventListener('webglcontextrestored', () => this.setup());
  }

  setup() {
    const gl = this.canvas.getContext('webgl2', { premultipliedAlpha: true, antialias: true });
    if (!gl) throw Error('WebGL2 is not available');
    const p = program(gl); gl.useProgram(p);
    this.u = {}; for (const n of ['view', 'box', 'eyeA', 'eyeB', 'gaze', 'blink', 'face', 'shadow']) this.u[n] = gl.getUniformLocation(p, 'u_' + n);
    gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, true);
    gl.uniform4f(this.u.view, ...VIEW);
    gl.uniform4f(this.u.eyeA, ...this.pose.eyes.slice(0, 4)); gl.uniform4f(this.u.eyeB, ...this.pose.eyes.slice(4));
    this.meshes = this.pose.layers.map((l, n) => {
      const [x0, y0, x1, y1] = l.box, cols = Math.ceil((x1 - x0) / GRID), rows = Math.ceil((y1 - y0) / GRID), rest = [], index = [];
      for (let r = 0; r <= rows; r++) for (let c = 0; c <= cols; c++) rest.push(x0 + (x1 - x0) * c / cols, y0 + (y1 - y0) * r / rows);
      for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) { const a = r * (cols + 1) + c, b = a + cols + 1; index.push(a, a + 1, b, a + 1, b + 1, b); }
      const tex = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, tex);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, this.images[n]); gl.generateMipmap(gl.TEXTURE_2D);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
      return this.mesh(gl, { ...l, tex, rest: new Float32Array(rest) }, index);
    });
    this.quad = this.mesh(gl, { rest: new Float32Array(8) }, [0, 1, 2, 1, 3, 2]);
    this.gl = gl; this.resize();
  }

  mesh(gl, m, index) {
    m.vao = gl.createVertexArray(); gl.bindVertexArray(m.vao);
    m.pos = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, m.pos); gl.bufferData(gl.ARRAY_BUFFER, m.rest.byteLength, gl.DYNAMIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    m.uv = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, m.uv); gl.bufferData(gl.ARRAY_BUFFER, m.rest, gl.DYNAMIC_DRAW); gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 2, gl.FLOAT, false, 0, 0);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(index), gl.STATIC_DRAW);
    m.count = index.length; m.out = new Float32Array(m.rest.length); return m;
  }

  resize() {
    const d = Math.min(devicePixelRatio || 1, 2), w = Math.round(this.canvas.clientWidth * d), h = Math.round(this.canvas.clientHeight * d);
    if (w && h && (this.canvas.width !== w || this.canvas.height !== h)) { this.canvas.width = w; this.canvas.height = h; }
  }

  // Where a crawling limb is: x along the floor, y lifted (negative is up).
  limb(name, s) {
    const l = LIMBS[name], u = (((s.phase + l.phase) % 1) + 1) % 1;
    if (u < SWING) { const t = u / SWING, e = t * t * (3 - 2 * t); return { x: (e * 2 - 1) * l.reach * s.gait * s.dir, y: -Math.sin(Math.PI * t) * l.lift * s.gait }; }
    return { x: (1 - 2 * (u - SWING) / (1 - SWING)) * l.reach * s.gait * s.dir, y: 0 };
  }

  bend(m, s) {
    const { head: h, mouth, hair, base, mid } = this.pose, crawl = this.name === 'crawl', rest = m.rest, out = m.out;
    const cr = Math.cos(s.roll), sr = Math.sin(s.roll);
    const cb = Math.cos(s.bodyRoll), sb = Math.sin(s.bodyRoll);
    const limb = crawl && LIMBS[m.part] ? this.limb(m.part, s) : null;
    const ca = Math.cos(s.arm), sa = Math.sin(s.arm), ch = Math.cos(s.hand), sh = Math.sin(s.hand);
    for (let i = 0; i < rest.length; i += 2) {
      const x0 = rest[i], y0 = rest[i + 1]; let x = x0, y = y0;
      if (m.part === 'body') {
        // The head is one solid piece: it tilts and moves from the neck and the face never stretches.
        // Only the neck and collar below the chin bend to follow it.
        const side = 45 * step(100, 260, Math.abs(x0 - h.px)), w = 1 - step(h.chin - side, h.chin + 115 - side, y0);
        if (w > 0) {
          let hx = x0, hy = y0;
          if (s.laugh) { const g = Math.exp(-(((x0 - mouth[0]) / 85) ** 2) - (((y0 - mouth[1] - 45) / 40) ** 2)); hy += g * 7 * s.laugh; }
          const t = Math.max(0, hair[1] - y0) / 120; hx += s.hair * t * t * 14;
          const dx = hx - h.px, dy = hy - h.py;
          x += (h.px + dx * cr - dy * sr + s.headX - x0) * w; y += (h.py + dx * sr + dy * cr + s.headY - y0) * w;
        }
        // Breathing: the chest lifts, and the tummy fills slightly.
        const chest = 1 - step(700, base, y0); y -= s.breath * 6 * chest;
        const belly = Math.exp(-(((y0 - 1010) / 130) ** 2)); x += (x0 - mid) / 300 * belly * s.breath * 3.5;
      } else if (m.part === 'arm') {
        const w = step(345, 235, x0) , wh = step(815, 745, y0) * w;
        let dx = x0 - 212, dy = y0 - 805; const px = 212 + dx + (dx * ch - dy * sh - dx) * wh, py = 805 + dy + (dx * sh + dy * ch - dy) * wh;
        dx = px - 280; dy = py - 880;
        x = px + (280 + dx * ca - dy * sa - px) * w; y = py + (880 + dx * sa + dy * ca - py) * w;
        y -= s.breath * 3.5;
      }
      // Body movement: roll and shift around the hips, lean, squash on the floor.
      let bx = mid + (x - mid) * cb - (y - 1080) * sb + s.bodyX, by = 1080 + (x - mid) * sb + (y - 1080) * cb + s.bodyY;
      bx = mid + (bx - mid) * (1 + s.squash * .55); by = base + (by - base) * (1 - s.squash);
      if (limb) {
        // The shoulder or hip follows the body; the hand or foot follows its own step.
        const w = step(m.from, m.to, y0), knee = Math.sin(Math.PI * w) * -limb.y * .28 * (m.part.endsWith('L') ? -1 : 1);
        bx += (x0 + limb.x - bx) * w + knee; by += (y0 + limb.y - by) * w;
      }
      out[i] = bx; out[i + 1] = by;
    }
  }

  shadow(x, y, rx, ry, a) {
    const gl = this.gl, q = this.quad, v = new Float32Array([x - rx, y - ry, x + rx, y - ry, x - rx, y + ry, x + rx, y + ry]);
    gl.bindVertexArray(q.vao); gl.bindBuffer(gl.ARRAY_BUFFER, q.pos); gl.bufferSubData(gl.ARRAY_BUFFER, 0, v); gl.bindBuffer(gl.ARRAY_BUFFER, q.uv); gl.bufferSubData(gl.ARRAY_BUFFER, 0, v);
    gl.uniform4f(this.u.box, x, y, rx, ry); gl.uniform1f(this.u.shadow, a); gl.drawElements(gl.TRIANGLES, q.count, gl.UNSIGNED_SHORT, 0);
  }

  draw(s) {
    const gl = this.gl; if (!gl || !this.canvas.width) return;
    gl.viewport(0, 0, this.canvas.width, this.canvas.height); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT);
    for (const [x, y, rx, ry, a] of this.pose.shadows) this.shadow(x + s.bodyX * .5, y, rx * (1 + s.squash), ry, a);
    if (this.name === 'crawl') for (const k in LIMBS) { const p = this.limb(k, s), [x, y, rx, ry] = LIMBS[k].shadow, up = -p.y / LIMBS[k].lift; this.shadow(x + p.x, y, rx * (1 + up * .15), ry, .42 * (1 - up * .75)); }
    gl.uniform1f(this.u.shadow, 0); gl.uniform2f(this.u.gaze, s.gazeX, s.gazeY); gl.uniform1f(this.u.blink, clamp(s.blink));
    for (const m of this.meshes) {
      this.bend(m, s); gl.bindVertexArray(m.vao); gl.bindBuffer(gl.ARRAY_BUFFER, m.pos); gl.bufferSubData(gl.ARRAY_BUFFER, 0, m.out);
      gl.bindTexture(gl.TEXTURE_2D, m.tex); gl.uniform4f(this.u.box, ...m.box); gl.uniform1f(this.u.face, m.part === 'body' ? 1 : 0);
      gl.drawElements(gl.TRIANGLES, m.count, gl.UNSIGNED_SHORT, 0);
    }
  }
}
window.RafiqBaby = { Figure, STRIDE, VIEW, LIMBS, SWING };
})();
