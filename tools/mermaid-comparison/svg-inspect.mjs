// Executed inside the browser so SVG transforms and geometry use the renderer's coordinates.
export function inspectSvg() {
  const root = document.querySelector('svg');
  if (!root) throw new Error('Missing SVG root');
  const bounds = root.getBoundingClientRect();
  const viewBox = root.viewBox.baseVal;
  if (!bounds.width || !bounds.height) throw new Error('Empty displayed SVG');
  const elements = [...root.querySelectorAll('text')].filter(el => el.textContent.trim());
  const labels = elements.map(el => {
    const box = el.getBoundingClientRect();
    return { text: el.textContent.trim(), bounds: [(box.x - bounds.x) / bounds.width, (box.y - bounds.y) / bounds.height,
      box.width / bounds.width, box.height / bounds.height] };
  });
  const parts = [...root.querySelectorAll('g.node[data-id],g.cluster[data-id],g.c4-boundary[data-id]')].map(el => {
    const box = el.getBoundingClientRect();
    const kind = el.classList.contains('node') ? 'Node' : 'Group';
    return { text: `${kind}:${el.getAttribute('data-id')}`, bounds: [(box.x - bounds.x) / bounds.width,
      (box.y - bounds.y) / bounds.height, box.width / bounds.width, box.height / bounds.height] };
  });
  const strokes = [...root.querySelectorAll('path,line,polyline,polygon,rect,circle,ellipse')].filter(el => {
    const style = getComputedStyle(el);
    return style.stroke !== 'none' && style.strokeWidth !== '0px' && style.visibility !== 'hidden';
  });
  const fills = [...root.querySelectorAll('path,polygon,rect,circle,ellipse')].filter(el => {
    const style = getComputedStyle(el);
    return style.fill !== 'none' && style.fillOpacity !== '0' && style.opacity !== '0' && style.visibility !== 'hidden';
  });
  const overlaps = [];
  for (const label of elements) {
    const textBox = label.getBoundingClientRect();
    if (!textBox.width || !textBox.height) continue;
    for (const [shape, kind] of [...strokes.map(el => [el, 'stroke']),
      ...fills.filter(el => label.compareDocumentPosition(el) & Node.DOCUMENT_POSITION_FOLLOWING).map(el => [el, 'later fill'])]) {
      const box = shape.getBoundingClientRect();
      const x1 = Math.max(box.left, textBox.left), x2 = Math.min(box.right, textBox.right);
      const y1 = Math.max(box.top, textBox.top), y2 = Math.min(box.bottom, textBox.bottom);
      if (x1 > x2 || y1 > y2) continue;
      const matrix = shape.getScreenCTM();
      if (!matrix || !shape.isPointInStroke || !shape.isPointInFill) continue;
      let inverse;
      try { inverse = matrix.inverse(); } catch { continue; }
      let hit = false;
      for (let y = y1; y <= y2 && !hit; y += 1) {
        for (let x = x1; x <= x2; x += 1) {
          const point = new DOMPoint(x, y).matrixTransform(inverse);
          if (kind === 'stroke' ? shape.isPointInStroke(point) : shape.isPointInFill(point)) { hit = true; break; }
        }
      }
      if (hit) overlaps.push({ text: label.textContent.trim(), element: shape.tagName, kind,
        geometry: shape.getAttribute('d') ?? shape.getAttribute('points') ?? null,
        bounds: [(textBox.x - bounds.x) / bounds.width, (textBox.y - bounds.y) / bounds.height,
          textBox.width / bounds.width, textBox.height / bounds.height] });
    }
  }
  return { viewBox: [viewBox.x, viewBox.y, viewBox.width, viewBox.height],
    displayed: [bounds.width, bounds.height], labels, parts, overlaps };
}
