import { writeFile } from 'node:fs/promises';
import path from 'node:path';

// Used inside the browser. The geometry sink emits separate fill and outline
// rectangles; those are one task, not two consecutive tasks.
export function measureTaskRectangles(taskIds) {
  const rectangles = [...document.querySelectorAll('svg rect[rx]')]
    .map(element => ['x', 'y', 'width', 'height'].map(key => Number(element.getAttribute(key))));
  const unique = [...new Map(rectangles.map(rectangle => [JSON.stringify(rectangle), rectangle])).values()];
  if (unique.length !== taskIds.length)
    throw new Error(`Expected ${taskIds.length} distinct task rectangles; got ${unique.length}`);
  return Object.fromEntries(taskIds.map((id, index) => [id, unique[index]]));
}

// Fixture-specific intrinsic geometry, not screenshot scaling or SVG byte differences.
export function validateGantt(rows) {
  const expectedWidths = new Map([[300, 60], [600, 180], [1200, 420]]);
  if (rows.length !== expectedWidths.size || new Set(rows.map(row => row.width)).size !== expectedWidths.size)
    throw new Error('Gantt sweep must contain 300, 600 and 1200 px exactly once');
  for (const row of rows) {
    const expected = expectedWidths.get(row.width);
    if (expected === undefined) throw new Error(`Unexpected Gantt width ${row.width}`);
    for (const engine of ['mermaid13', 'diagrammaAdaptive']) {
      for (const task of ['compile', 'test']) {
        const actual = row[engine]?.tasks?.[task];
        if (!actual || actual.length !== 4 || actual.some(value => !Number.isFinite(value))
          || actual[2] <= 0 || actual[3] <= 0)
          throw new Error(`${engine} Gantt ${task} has invalid geometry at ${row.width}px`);
      }
      if (Math.abs(row[engine].tasks.compile[2] - expected) > 0.1)
        throw new Error(`${engine} Gantt compile width must be ${expected} at ${row.width}px`);
      const { compile, test } = row[engine].tasks;
      if (Math.abs(test[0] - compile[0] - compile[2]) > 0.1 || Math.abs(test[2] - compile[2] * 1.5) > 0.1)
        throw new Error(`${engine} Gantt test must follow compile and preserve the 3:2 duration ratio at ${row.width}px`);
      if (test[1] < compile[1] + compile[3])
        throw new Error(`${engine} Gantt task rows overlap at ${row.width}px`);
    }
  }
}

export async function persistMeasurements(output, results) {
  const data = results.map(row => Object.fromEntries(Object.entries(row).map(([key, value]) =>
    [key, ['mermaid13', 'diagrammaBaseline', 'diagrammaAdaptive'].includes(key)
      ? Object.fromEntries(Object.entries(value).filter(([field]) => field !== 'image')) : value])));
  await writeFile(path.join(output, 'measurements.json'), JSON.stringify(data, null, 2));
}
