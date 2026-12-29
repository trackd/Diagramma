// Unique exact text matching avoids guessing identities for repeated labels.
export function compareLabels(reference, actual) {
  const index = labels => {
    const groups = new Map();
    for (const label of labels) {
      const text = label.text.replace(/\s+/g, ' ').trim();
      if (!text) continue;
      const group = groups.get(text) ?? [];
      group.push(label.bounds);
      groups.set(text, group);
    }

    return groups;
  };
  const a = index(reference), b = index(actual);
  const matches = [], unmatched = [], ambiguous = [];
  for (const text of new Set([...a.keys(), ...b.keys()])) {
    const left = a.get(text) ?? [], right = b.get(text) ?? [];
    if (left.length > 1 || right.length > 1) {
      ambiguous.push({ text, reference: left.length, actual: right.length });
      continue;
    }
    if (!left.length || !right.length) {
      unmatched.push({ text, reference: left.length, actual: right.length });
      continue;
    }
    const delta = left[0].map((value, i) => right[0][i] - value);
    const error = delta.reduce((sum, value) => sum + Math.abs(value), 0) / 4;
    matches.push({ text, reference: left[0], actual: right[0], delta, error });
  }
  matches.sort((x, y) => y.error - x.error);
  return {
    score: matches.length ? 1 - Math.min(1, matches.reduce((sum, item) => sum + item.error, 0) / matches.length) : null,
    matches, unmatched, ambiguous,
  };
}

// Scene part bounds are intrinsic; normalize them to the SVG viewBox before comparing.
export function compareParts(reference, actual, viewBox) {
  const [x, y, width, height] = viewBox;
  if (!(width > 0 && height > 0)) throw new Error('Empty Diagramma viewBox.');
  const parts = actual.filter(part => part.Id && (part.Kind === 'Node' || part.Kind === 'Group')).map(part => ({
    text: `${part.Kind}:${part.Id}`,
    bounds: [(part.Bounds[0] - x) / width, (part.Bounds[1] - y) / height, part.Bounds[2] / width, part.Bounds[3] / height],
  }));
  return compareLabels(reference, parts);
}
