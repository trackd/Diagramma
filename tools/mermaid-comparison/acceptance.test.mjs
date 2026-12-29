import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { mkdtemp, readFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { persistMeasurements, validateGantt } from './acceptance.mjs';

const ganttRows = () => [300, 600, 1200].map((width, index) => {
  const barWidth = [60, 180, 420][index];
  const tasks = { compile: [75, 50, barWidth, 20], test: [75 + barWidth, 74, barWidth * 1.5, 20] };
  return { name: 'gantt', width, mermaid13: { tasks: structuredClone(tasks), image: 'preview' },
    diagrammaAdaptive: { tasks: structuredClone(tasks), image: 'preview' },
    diagrammaBaseline: { tasks: { compile: [75, 35, 420, 20] }, image: 'preview' } };
});

test('Gantt accepts expected geometry including equality to baseline at 1200 px', () => {
  assert.doesNotThrow(() => validateGantt(ganttRows()));
});

test('Gantt rejects fixed widths and mismatched task positions', () => {
  const fixed = ganttRows();
  fixed[0].diagrammaAdaptive.tasks.compile[2] = 420;
  assert.throws(() => validateGantt(fixed), /compile width must be 60/);
  const moved = ganttRows();
  moved[1].diagrammaAdaptive.tasks.test[0] += 5;
  assert.throws(() => validateGantt(moved), /test must follow compile/);
  const reference = ganttRows();
  reference[0].mermaid13.tasks.compile[2] = 420;
  assert.throws(() => validateGantt(reference), /compile width must be 60/);
});

test('Gantt rejects missing widths and nonfinite geometry', () => {
  assert.throws(() => validateGantt(ganttRows().slice(1)), /exactly once/);
  const rows = ganttRows();
  rows[0].diagrammaAdaptive.tasks.test[1] = NaN;
  assert.throws(() => validateGantt(rows), /invalid geometry/);
});

test('measurement evidence survives a later validation failure without embedded previews', async () => {
  const output = await mkdtemp(path.join(tmpdir(), 'diagramma-acceptance-'));
  try {
    const rows = ganttRows();
    rows[0].diagrammaAdaptive.tasks.compile[2] = 420;
    await persistMeasurements(output, rows);
    assert.throws(() => validateGantt(rows), /compile width must be 60/);
    const saved = JSON.parse(await readFile(path.join(output, 'measurements.json'), 'utf8'));
    assert.equal(saved.length, 3);
    assert.equal(saved[0].diagrammaAdaptive.tasks.compile[2], 420);
    assert.equal(saved[0].width, 300);
    assert.ok(!JSON.stringify(saved).includes('preview'));
  } finally {
    await rm(output, { recursive: true, force: true });
  }
});

test('Gantt allows visual spacing differences while rejecting overlapping task rows', () => {
  const rows = ganttRows();
  for (const row of rows) {
    row.diagrammaAdaptive.tasks.compile[1] += 12;
    row.diagrammaAdaptive.tasks.test[1] += 20;
  }
  assert.doesNotThrow(() => validateGantt(rows));
  rows[0].diagrammaAdaptive.tasks.test[1] = rows[0].diagrammaAdaptive.tasks.compile[1];
  assert.throws(() => validateGantt(rows), /rows overlap/);
});
