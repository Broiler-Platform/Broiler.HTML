import assert from 'node:assert/strict';
import { promises as fs } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import test from 'node:test';

import { resolvePlatformReference } from './common.mjs';
import { findUnusedPlatformReferences } from './validate-manifest.mjs';

async function withReferences(files, run) {
  const root = await fs.mkdtemp(path.join(os.tmpdir(), 'html52-references-'));
  try {
    for (const file of files) {
      await fs.mkdir(path.dirname(path.join(root, file)), { recursive: true });
      await fs.writeFile(path.join(root, file), '');
    }
    await run(root);
  } finally {
    await fs.rm(root, { recursive: true, force: true });
  }
}

test('a reference of the system goes before the common one, on that system only', () =>
  withReferences(['images/a.png', 'images/b.png', 'images/linux/a.png'], async (root) => {
    const a = path.join(root, 'images', 'a.png');
    const b = path.join(root, 'images', 'b.png');
    assert.equal(await resolvePlatformReference(a, 'linux'), path.join(root, 'images', 'linux', 'a.png'));
    assert.equal(await resolvePlatformReference(a, 'win32'), a);
    assert.equal(await resolvePlatformReference(b, 'linux'), b);
  }));

test('a reference of a system without a used common reference is found', () =>
  withReferences(['images/a.png', 'images/linux/a.png', 'images/linux/gone.png'], async (root) => {
    const unused = await findUnusedPlatformReferences([path.join(root, 'images', 'a.png')]);
    assert.deepEqual(unused, [path.join(root, 'images', 'linux', 'gone.png')]);
  }));
