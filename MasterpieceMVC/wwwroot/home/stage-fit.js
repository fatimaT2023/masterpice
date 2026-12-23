/* Keeps the cards of the scroll scenes below their heading and above the button on every screen height.
   Each card stays where its CSS puts it (data: usual middle, in % of the stage) and only moves or shrinks when there is no room. */
(() => {
  'use strict';
  const GAP = 18;
  const scenes = [
    { stage: '.qa-stage', head: '.qa-head', cards: [['.qa-card', 58]] },
    { stage: '.sp-stage', head: '.sp-head', end: '.sp-end', cards: [['.sp-laptop', 57], ['.sp-phone', 58]], from: 801 }
  ];
  scenes.forEach(scene => {
    const stage = document.querySelector(scene.stage); if (!stage) return;
    const head = stage.querySelector(scene.head), end = scene.end && stage.querySelector(scene.end);
    const cards = scene.cards.map(([q, middle]) => [stage.querySelector(q), middle]);
    const fit = () => {
      const H = stage.clientHeight, on = innerWidth >= (scene.from || 0);
      const top = head.offsetTop + head.offsetHeight + GAP, bottom = (end ? end.offsetTop : H) - GAP;
      cards.forEach(([card, middle]) => {
        card.style.removeProperty('--fit'); card.style.removeProperty('--mid');
        if (!on) return;
        const size = Math.min(1, (bottom - top) / card.offsetHeight), half = card.offsetHeight * size / 2;
        const mid = Math.min(Math.max(H * middle / 100, top + half), bottom - half);
        card.style.setProperty('--fit', size.toFixed(3)); card.style.setProperty('--mid', (mid / H * 100).toFixed(2) + '%');
      });
    };
    const watch = new ResizeObserver(fit); watch.observe(stage); watch.observe(head);
    fit();
  });
})();
