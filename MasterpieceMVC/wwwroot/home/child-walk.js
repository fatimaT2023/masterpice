/* The older RAFIQ children walk the way people do. Each drawing was cut into a body, two arms, two legs and two shoes
   (assets/growth/walk-*.webp). For every moment of a step this file decides where each foot is: the heel lands, the foot lies
   flat and stays on its spot while the body passes over it, the heel lifts, the toes push off, and the leg swings through with a
   bent knee. Hips and knees are worked out from the feet, and each arm swings with the opposite leg.
   growth.js says how far he has walked (1 = a left and a right step), so the walk follows the scroll both ways.
   Coordinates are pixels of the 1122 x 1402 drawings; near / far = the side closer to us / the other side. */
(() => {
'use strict';
const W = 1122, H = 1402, RAD = Math.PI / 180, STANCE = .6;      // STANCE: share of a step cycle a foot spends on the floor
const clamp = (v, a = 0, b = 1) => Math.max(a, Math.min(b, v)), ease = (a, b, v) => { v = clamp((v - a) / (b - a)); return v * v * (3 - 2 * v); };
/* s, e, w: shoulder, elbow, wrist. reach: half a step on the floor, in leg lengths. swing, bend: arm degrees.
   twinLeg / twinArm: the far one is half hidden in the drawing, so the near one is painted there too, a little darker.
   parts: [x, y, width, height in the drawing, x, y in the picture file]. */
const AGES = {
  1: { src: 'walk-04', ground: 1322, near: { hip: [510, 905], knee: [482, 1075], ankle: [458, 1195], heel: [395, 1290], toe: [505, 1295] }, far: { hip: [672, 905], knee: [672, 1075], ankle: [672, 1215], heel: [612, 1310], toe: [790, 1322] }, nearArm: { s: [490, 605], e: [445, 745], w: [468, 810] }, farArm: { s: [715, 622], e: [755, 745], w: [792, 820] }, reach: 0.27, swing: 13, bend: 18, shoeOver: 1,
    parts: { size: [1024, 1175], farArm: [694, 562, 156, 351, 638, 0], farFoot: [606, 1198, 188, 131, 307, 840], farLeg: [571, 867, 182, 391, 452, 0], nearFoot: [386, 1148, 125, 152, 178, 840], nearLeg: [416, 877, 204, 339, 798, 0], body: [350, 60, 448, 836, 0, 0], nearArm: [394, 559, 174, 335, 0, 840] } },
  2: { src: 'walk-07', twinLeg: 1, ground: 1332, near: { hip: [560, 885], knee: [640, 1065], ankle: [695, 1235], heel: [672, 1332], toe: [862, 1240] }, far: { hip: [632, 885], knee: [535, 1060], ankle: [460, 1222], heel: [380, 1282], toe: [560, 1308] }, nearArm: { s: [488, 570], e: [420, 745], w: [385, 860] }, farArm: { s: [694, 572], e: [745, 735], w: [785, 805] }, reach: 0.33, swing: 15, bend: 11,
    parts: { size: [1024, 1234], farArm: [678, 541, 170, 363, 297, 849], farFoot: [372, 1163, 195, 151, 693, 849], farLeg: [393, 841, 293, 385, 0, 849], nearFoot: [649, 1184, 218, 155, 471, 849], nearLeg: [474, 838, 289, 427, 617, 0], body: [371, 30, 403, 845, 0, 0], nearArm: [333, 521, 206, 457, 407, 0] } },
  3: { src: 'walk-11', twinLeg: 1, ground: 1320, near: { hip: [560, 805], knee: [634, 1015], ankle: [688, 1213], heel: [643, 1320], toe: [840, 1285] }, far: { hip: [628, 805], knee: [520, 985], ankle: [443, 1155], heel: [363, 1185], toe: [540, 1270] }, nearArm: { s: [492, 508], e: [425, 665], w: [390, 800] }, farArm: { s: [702, 505], e: [748, 640], w: [800, 718] }, reach: 0.33, swing: 15, bend: 11,
    parts: { size: [1024, 1188], farArm: [680, 468, 180, 342, 303, 782], farFoot: [351, 1098, 192, 180, 487, 782], farLeg: [379, 761, 299, 406, 0, 782], nearFoot: [634, 1164, 211, 160, 683, 782], nearLeg: [471, 754, 271, 494, 362, 0], body: [408, 20, 358, 778, 0, 0], nearArm: [350, 458, 192, 466, 637, 0] } },
  4: { src: 'walk-14', twinArm: 1, ground: 1322, near: { hip: [505, 770], knee: [468, 975], ankle: [422, 1145], heel: [358, 1160], toe: [492, 1255] }, far: { hip: [632, 770], knee: [655, 1000], ankle: [703, 1212], heel: [672, 1320], toe: [850, 1255] }, nearArm: { s: [478, 440], e: [488, 605], w: [590, 745] }, farArm: { s: [668, 470], e: [672, 625], w: [715, 755] }, reach: 0.33, swing: 15, bend: 11,
    parts: { size: [1024, 1152], farArm: [642, 437, 124, 430, 517, 0], farFoot: [657, 1160, 197, 163, 406, 730], farLeg: [536, 707, 223, 544, 290, 0], nearFoot: [351, 1092, 145, 170, 257, 730], nearLeg: [376, 729, 227, 426, 645, 0], body: [420, 24, 286, 726, 0, 0], nearArm: [413, 396, 253, 422, 0, 730] } },
  5: { src: 'walk-18', twinLeg: 1, ground: 1338, near: { hip: [545, 770], knee: [638, 1000], ankle: [706, 1230], heel: [688, 1340], toe: [880, 1270] }, far: { hip: [612, 770], knee: [492, 1000], ankle: [408, 1202], heel: [325, 1255], toe: [522, 1303] }, nearArm: { s: [440, 455], e: [390, 620], w: [352, 765] }, farArm: { s: [685, 455], e: [737, 605], w: [795, 705] }, reach: 0.33, swing: 15, bend: 11,
    parts: { size: [1024, 1216], farArm: [655, 416, 200, 391, 198, 726], farFoot: [320, 1143, 203, 167, 402, 726], farLeg: [349, 708, 312, 498, 609, 0], nearFoot: [664, 1177, 219, 166, 609, 726], nearLeg: [457, 709, 309, 558, 296, 0], body: [400, 30, 292, 722, 0, 0], nearArm: [303, 409, 194, 490, 0, 726] } }
};
const ORDER = ['farArm', 'farFoot', 'farLeg', 'nearFoot', 'nearLeg', 'body', 'nearArm'];
const VERT = `attribute vec2 a_pos, a_tex; varying vec2 v; uniform vec2 u_size; void main(){ v = a_tex / u_size; gl_Position = vec4(a_pos.x / ${W}. * 2. - 1., 1. - a_pos.y / ${H}. * 2., 0., 1.); }`;
const FRAG = 'precision mediump float; varying vec2 v; uniform sampler2D u_img; uniform float u_shade; void main(){ vec4 c = texture2D(u_img, v); gl_FragColor = vec4(c.rgb * u_shade, c.a); }';

const dist = (p, q) => Math.hypot(q[0] - p[0], q[1] - p[1]);
const lean = (p, q) => Math.atan2(q[0] - p[0], q[1] - p[1]);      // angle of a bone hanging down; + is forward
// Move a point with a bone: the joint goes from "from" to "to", the bone turns forward by t and is k times as long.
const carry = (x, y, from, to, t, k = 1) => { const c = Math.cos(t) * k, s = Math.sin(t) * k, dx = x - from[0], dy = y - from[1]; return [to[0] + dx * c + dy * s, to[1] - dx * s + dy * c]; };

/* What never changes for one leg: bone lengths and the shoe lying flat. */
function measureLeg(l) {
  const flat = Math.atan2(l.toe[1] - l.heel[1], l.toe[0] - l.heel[0]), dx = l.ankle[0] - l.heel[0], dy = l.ankle[1] - l.heel[1];
  return { ...l, sole: l.ankle, at: l.hip, thigh: dist(l.hip, l.knee), shin: dist(l.knee, l.ankle), flat, ball: dist(l.heel, l.toe) * .7,
    ax: dx * Math.cos(flat) + dy * Math.sin(flat), up: -(-dx * Math.sin(flat) + dy * Math.cos(flat)) };
}
/* Where the ankle is and how the shoe is tilted (+ = toes up) at moment u of the step (0 = the heel lands).
   x is measured from the hip, y up from the floor. */
function footAt(l, u, half, inward) {
  const pivot = (contact, floorX, t) => { const x = l.ax - contact, c = Math.cos(t), s = Math.sin(t); return { x: inward + floorX + x * c - l.up * s, y: x * s + l.up * c, t }; };
  const stance = q => {
    const heel = half * (1 - 2 * q / STANCE) - l.ax + half * .06;     // the floor carries the planted foot straight back
    if (q < .1) return pivot(0, heel, 17 * RAD * (1 - ease(0, .1, q)));
    return pivot(l.ball, heel + l.ball, -46 * RAD * clamp((q - .33) / (STANCE - .33)) ** 1.7);
  };
  if (u <= STANCE) return stance(u);
  const s = (u - STANCE) / (1 - STANCE), a = stance(STANCE), b = stance(0), back = -2 * half / STANCE * (1 - STANCE);
  const h = [2 * s ** 3 - 3 * s * s + 1, s ** 3 - 2 * s * s + s, 3 * s * s - 2 * s ** 3, s ** 3 - s * s];
  const t = a.t + (b.t - a.t) * ease(0, .88, s), x = h[0] * a.x + h[1] * -back * .5 + h[2] * b.x + h[3] * back;
  let y = a.y + (b.y - a.y) * ease(0, .8, s);
  const low = Math.min(-l.ax * Math.sin(t) - l.up * Math.cos(t), (l.ball / .7 - l.ax) * Math.sin(t) - l.up * Math.cos(t));   // heel or toe, whichever is lower
  y = Math.max(y, -low + 9 * Math.sin(Math.PI * s));                  // the toes just clear the floor
  return { x, y, t };
}
/* Hip and ankle are known: bend the knee forward to join them. */
function legPose(l, hip, foot, floor, k) {
  const ankle = [hip[0] + foot.x, floor - foot.y], a = l.thigh * k, b = l.shin * k, d = clamp(dist(hip, ankle), Math.abs(a - b) + 1, (a + b) * .9995);
  const t = lean(hip, ankle) + Math.acos(clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1)), knee = [hip[0] + Math.sin(t) * a, hip[1] + Math.cos(t) * a];
  return { hip, knee, ankle, thigh: t - lean(l.hip, l.knee), shin: lean(knee, ankle) - lean(l.knee, l.ankle), foot: foot.t + l.flat, k };
}

class Walker {
  constructor() {
    const canvas = this.canvas = document.createElement('canvas'), gl = this.gl = canvas.getContext('webgl2', { premultipliedAlpha: true, antialias: true });
    canvas.className = 'growth-walk'; canvas.setAttribute('aria-hidden', 'true');
    if (!gl) throw Error('WebGL2 is not available');
    const p = gl.createProgram();
    for (const [type, src] of [[gl.VERTEX_SHADER, VERT], [gl.FRAGMENT_SHADER, FRAG]]) { const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); gl.attachShader(p, s); }
    gl.bindAttribLocation(p, 0, 'a_pos'); gl.bindAttribLocation(p, 1, 'a_tex'); gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw Error('link');
    gl.useProgram(p); this.size = gl.getUniformLocation(p, 'u_size'); this.shade = gl.getUniformLocation(p, 'u_shade');
    gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, true);
    this.pos = gl.createBuffer(); this.uv = gl.createBuffer(); this.index = gl.createBuffer();
    gl.enableVertexAttribArray(0); gl.enableVertexAttribArray(1);
    this.tex = gl.createTexture(); this.age = 0; this.lost = false;
    canvas.addEventListener('webglcontextlost', () => { this.lost = true; canvas.remove(); });
  }

  // The cut picture of an age, loaded once.
  static load(age) {
    const a = AGES[age]; if (a.img) return a.ready;
    a.img = new Image(); a.img.src = '/home/assets/growth/' + a.src + '.webp'; return a.ready = a.img.decode();
  }

  // Put this age on the canvas, exactly over its drawing.
  wear(age, img) {
    if (this.age === age) return;
    const gl = this.gl, a = this.a = AGES[age], uv = [], index = []; this.age = age;
    this.near = measureLeg(a.near); this.far = measureLeg(a.far); this.farArm = { ...a.farArm, at: a.farArm.s };
    if (a.twinLeg) Object.assign(this.far, { at: [a.far.hip[0] - 26, a.far.hip[1] + 6], hip: a.near.hip, knee: a.near.knee, ankle: a.near.ankle, thigh: this.near.thigh, shin: this.near.shin });
    if (a.twinArm) this.farArm = { ...a.nearArm, at: [a.farArm.s[0] - 24, a.farArm.s[1] + 8] };
    this.full = Math.max(this.near.thigh + this.near.shin, this.far.thigh + this.far.shin) * .99; this.half = this.full * a.reach; this.inward = (this.far.at[0] - this.near.at[0]) * .1;
    gl.bindTexture(gl.TEXTURE_2D, this.tex); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, a.img); gl.generateMipmap(gl.TEXTURE_2D);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    gl.uniform2f(this.size, ...a.parts.size);
    // One grid per part, all in the order they are painted.
    const order = a.shoeOver ? ['farArm', 'farLeg', 'farFoot', 'nearLeg', 'nearFoot', 'body', 'nearArm'] : ORDER, rest = []; this.parts = [];
    for (const name of order) {
      const twin = a.twinLeg && name === 'farLeg' || a.twinArm && name === 'farArm', [x, y, w, h, u, v] = a.parts[twin ? name.replace('far', 'near') : name], cols = Math.ceil(w / 14), rows = Math.ceil(h / 14), first = rest.length / 2, start = index.length;
      for (let r = 0; r <= rows; r++) for (let c = 0; c <= cols; c++) { rest.push(x + w * c / cols, y + h * r / rows); uv.push(u + w * c / cols, v + h * r / rows); }
      for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) { const i = first + r * (cols + 1) + c, j = i + cols + 1; index.push(i, i + 1, j, i + 1, j + 1, j); }
      this.parts.push([name, first * 2, rest.length, start, index.length - start, !twin ? 1 : a.twinArm ? .98 : .94]);
    }
    this.rest = new Float32Array(rest); this.out = new Float32Array(rest.length);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.uv); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(uv), gl.STATIC_DRAW); gl.vertexAttribPointer(1, 2, gl.FLOAT, false, 0, 0);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, this.index); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(index), gl.STATIC_DRAW);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.pos); gl.bufferData(gl.ARRAY_BUFFER, this.out, gl.DYNAMIC_DRAW); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    this.canvas.style.transform = img.style.transform; img.style.visibility = 'hidden'; img.after(this.canvas); this.resize();
  }

  resize() {
    const c = this.canvas, d = Math.min(devicePixelRatio || 1, 2), w = Math.round(c.clientWidth * d), h = Math.round(c.clientHeight * d);
    if (w && h && (c.width !== w || c.height !== h)) { c.width = w; c.height = h; }
  }

  // For the prints on the floor, in heights of the drawing: the length of a left and a right step, and where each shoe lands (from the middle).
  get stride() { return 2 * this.half / STANCE / H; }
  lands(far) { const l = far ? this.far : this.near; return (l.at[0] + (far ? -1 : 1) * this.inward + this.half * 1.06 - l.ax + l.ball / 1.4 - W / 2) / H; }

  // All joints at this moment. step: 0 = the near heel lands, .5 = the far heel lands.
  pose(step) {
    const a = this.a, n = this.near, f = this.far, u = step - Math.floor(step), beat = Math.cos(4 * Math.PI * (u - .04));
    const full = this.full, half = this.half, high = full * .960;
    const mid = a.ground - n.up - high - n.at[1], drop = mid + full * .022 * beat;       // the hips are lowest when both feet are down
    const farFloor = a.ground - 13, kn = full / (n.thigh + n.shin), kf = (farFloor - f.up - f.at[1] - mid) / .960 / (f.thigh + f.shin);
    const inward = this.inward;                                             // people put their feet nearly in one line
    const arms = Math.cos(2 * Math.PI * (u - .03)), turn = arms * .9 * RAD;
    return { drop, turn,
      near: legPose(n, [n.at[0], n.at[1] + drop], footAt(n, u, half, inward), a.ground, kn),
      far: legPose(f, [f.at[0], f.at[1] + drop], footAt(f, (u + .5) % 1, half, -inward), farFloor, kf),
      nearArm: [(-arms * a.swing - 11) * RAD, (a.bend + (1 - arms) * a.bend * .55) * RAD], farArm: [(a.twinArm ? arms * 9 + 14 : arms * a.swing + 5) * RAD, (a.bend + (1 + arms) * a.bend * .55) * RAD] };
  }

  draw(step) {
    const gl = this.gl, a = this.a, c = this.canvas; if (this.lost || !a || !c.width) return;
    const p = this.pose(step), rest = this.rest, out = this.out, centre = [(a.near.hip[0] + a.far.hip[0]) / 2, a.near.hip[1]], moved = [centre[0], centre[1] + p.drop];
    const trunk = (x, y) => carry(x, y, centre, moved, p.turn * ease(centre[1], centre[1] - 200, y));
    for (const [name, from, to] of this.parts) {
      const side = name.startsWith('near') ? 'near' : 'far';
      for (let i = from; i < to; i += 2) {
        const x = rest[i], y = rest[i + 1]; let q;
        if (name === 'body') q = trunk(x, y);
        else if (name.endsWith('Foot')) { const l = this[side], s = p[side]; q = carry(x, y, l.sole, s.ankle, s.foot); }
        else if (name.endsWith('Leg')) {
          const l = this[side], s = p[side], w = ease(l.knee[1] - 60, l.knee[1] + 60, y), top = ease(l.hip[1] - 40, l.hip[1] + 90, y);
          const up = carry(x, y, l.hip, s.hip, s.thigh * top, 1 + (s.k - 1) * top), low = carry(x, y, l.knee, s.knee, s.shin, s.k);
          q = [up[0] + (low[0] - up[0]) * w, up[1] + (low[1] - up[1]) * w];
        } else {
          const l = name === 'farArm' ? this.farArm : { ...a.nearArm, at: a.nearArm.s }, [swing, bend] = p[name], d = lean(l.s, l.e), fore = lean(l.e, l.w), shoulder = trunk(...l.at);
          const along = ((x - l.e[0]) * Math.sin(d) + (y - l.e[1]) * Math.cos(d)), w = ease(-38, 38, along), top = ease(l.s[1] - 50, l.s[1] + 45, y);
          const up = carry(x, y, l.s, shoulder, (swing - d) * top), elbow = carry(...l.e, l.s, shoulder, swing - d), low = carry(x, y, l.e, elbow, swing + bend - fore);
          q = [up[0] + (low[0] - up[0]) * w, up[1] + (low[1] - up[1]) * w];
        }
        out[i] = q[0]; out[i + 1] = q[1];
      }
    }
    gl.viewport(0, 0, c.width, c.height); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT);
    gl.bufferSubData(gl.ARRAY_BUFFER, 0, out); for (const [, , , start, count, shade] of this.parts) { gl.uniform1f(this.shade, shade); gl.drawElements(gl.TRIANGLES, count, gl.UNSIGNED_SHORT, start * 2); }
  }
}
window.RafiqWalker = Walker;
})();
