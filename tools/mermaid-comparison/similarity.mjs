// Fixed-viewport foreground similarity for triage, not a semantic parity measure.
export function comparePixels(reference, actual, width, height, radius = 2, tolerance = 36) {
  if (reference.length !== width * height * 4 || actual.length !== reference.length)
    throw new Error('Images must have identical dimensions and RGBA data.');
  const offsets = [];
  for (let y = -radius; y <= radius; y++)
    for (let x = -radius; x <= radius; x++)
      if (x * x + y * y <= radius * radius) offsets.push([x, y]);
  offsets.sort((a, b) => a[0] * a[0] + a[1] * a[1] - b[0] * b[0] - b[1] * b[1]);
  const foreground = (data, i) => Math.min(data[i], data[i + 1], data[i + 2]) < 245;
  const similar = (a, i, b, j) =>
    Math.abs(a[i] - b[j]) <= tolerance &&
    Math.abs(a[i + 1] - b[j + 1]) <= tolerance &&
    Math.abs(a[i + 2] - b[j + 2]) <= tolerance;
  function count(source, target) {
    let total = 0, unmatched = 0;
    for (let y = 0; y < height; y++) {
      for (let x = 0; x < width; x++) {
        const i = (y * width + x) * 4;
        if (!foreground(source, i)) continue;
        total++;
        let found = false;
        for (const [dx, dy] of offsets) {
          const xx = x + dx, yy = y + dy;
          if (xx < 0 || xx >= width || yy < 0 || yy >= height) continue;
          const j = (yy * width + xx) * 4;
          if (foreground(target, j) && similar(source, i, target, j)) {
            found = true;
            break;
          }
        }
        if (!found) unmatched++;
      }
    }
    return { total, unmatched };
  }
  const a = count(reference, actual), b = count(actual, reference);
  const total = a.total + b.total;
  return { score: total ? 1 - (a.unmatched + b.unmatched) / total : 1, reference: a, actual: b };
}
