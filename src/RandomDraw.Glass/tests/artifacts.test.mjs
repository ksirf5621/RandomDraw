import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const assets = path.resolve(here, '../../RandomDraw.App/GlassAssets');
const html = fs.readFileSync(path.join(assets, 'index.html'), 'utf8');

test('the production build is self-contained and references local hashed assets', () => {
  assert.match(html, /<html lang="zh-CN">/);
  assert.match(html, /<div id="root"><\/div>/);
  assert.doesNotMatch(html, /<script[^>]+src="https?:/i);
  assert.doesNotMatch(html, /<link[^>]+href="https?:/i);
  const script = html.match(/src="\.\/(assets\/index-[^"]+\.js)"/)?.[1];
  const style = html.match(/href="\.\/(assets\/index-[^"]+\.css)"/)?.[1];
  assert.ok(script, 'hashed JS entry');
  assert.ok(style, 'hashed CSS entry');
  assert.ok(fs.statSync(path.join(assets, script)).size > 100_000);
  assert.ok(fs.statSync(path.join(assets, style)).size > 10_000);
});

test('the bundle contains the real liquid-glass-react surface, accessible control ids, and tier-aware fallbacks', () => {
  const jsEntry = html.match(/src="\.\/(assets\/index-[^"]+\.js)"/)[1];
  const cssEntry = html.match(/href="\.\/(assets\/index-[^"]+\.css)"/)[1];
  const js = fs.readFileSync(path.join(assets, jsEntry), 'utf8');
  const css = fs.readFileSync(path.join(assets, cssEntry), 'utf8');
  for (const marker of [
    'glass__warp',
    'displacementScale',
    'primary-draw',
    'history-close',
    'settings-apply',
    'reset-confirm',
  ]) {
    assert.ok(js.includes(marker), `JS includes ${marker}`);
  }
  for (const marker of [
    '.glass__warp',
    '.glass-overlay',
    '.tier-1.phase-rolling',
    'prefers-reduced-motion',
    '.hit-button',
  ]) {
    assert.ok(css.includes(marker), `CSS includes ${marker}`);
  }
});
