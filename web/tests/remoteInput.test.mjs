import { test } from 'node:test';
import assert from 'node:assert/strict';
import { NativeTouchController, videoCoordinates } from '../src/remoteInput.ts';

test('ignores letterbox bars and maps the rendered image', () => {
  const rect = { left: 10, top: 20, width: 1000, height: 1000 };
  assert.equal(videoCoordinates(rect, 1920, 1080, 510, 25), null);
  assert.deepEqual(videoCoordinates(rect, 1920, 1080, 510, 520), { x: 0.5, y: 0.5 });
  const corner = videoCoordinates(rect, 1920, 1080, 10, 238.75);
  assert.ok(corner && Math.abs(corner.x) < 1e-10 && Math.abs(corner.y) < 1e-10);
  assert.equal(videoCoordinates(rect, 0, 0, 10, 20), null);
});
test('maps pillarbox and portrait layouts', () => {
  const rect = { left: 0, top: 0, width: 1000, height: 500 };
  assert.equal(videoCoordinates(rect, 500, 1000, 10, 250), null);
  assert.deepEqual(videoCoordinates(rect, 500, 1000, 500, 250), { x: 0.5, y: 0.5 });
});
test('allocates stable contact IDs and releases at the last sent location', () => {
  const messages = [];
  const input = new NativeTouchController(m => messages.push(m));
  input.down(99, { x: 0.1, y: 0.2 });
  input.down(400, { x: 0.8, y: 0.9 });
  input.move(99, { x: 0.2, y: 0.3 });
  input.up(99);
  assert.deepEqual(messages.map(m => [m.id, m.state]), [[1, 'down'], [2, 'down'], [1, 'move'], [1, 'up']]);
  assert.equal(messages[3].x, 0.2);
  input.release();
  assert.equal(input.active, false);
  assert.equal(messages.at(-2).state, 'cancel');
  assert.equal(messages.at(-1).type, 'input.release');
});
test('limits contacts to ten and ignores duplicate pointerdown and release', () => {
  const messages = [];
  const input = new NativeTouchController(m => messages.push(m));
  for (let i = 0; i < 10; i++) assert.equal(input.down(i, { x: 0.5, y: 0.5 }), true);
  assert.equal(input.down(11, { x: 0.5, y: 0.5 }), false);
  assert.equal(input.down(0, { x: 0.5, y: 0.5 }), false);
  input.up(500);
  assert.equal(messages.length, 10);
  input.up(3, true);
  input.down(12, { x: 0.5, y: 0.5 });
  assert.equal(messages.at(-1).id, 4);
});
