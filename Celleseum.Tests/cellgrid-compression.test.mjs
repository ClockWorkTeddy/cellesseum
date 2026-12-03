import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { gzipSync } from 'node:zlib';
import { test } from 'node:test';

const source = await readFile(new URL('../Celleseum.Web/wwwroot/js/cellgrid.js', import.meta.url), 'utf8');
const grid = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);

function createCanvas() {
    const frames = [];
    const stats = Object.fromEntries(['step', 'plants', 'grazers', 'score'].map(name => [name, { textContent: '' }]));
    const saturationStats = [{ id: 'stat-grazer-0', textContent: '' }, { id: 'stat-grazer-1', textContent: '' }];
    const ctx = {
        fillRect() {},
        createImageData: (width, height) => ({ data: new Uint8ClampedArray(width * height * 4) }),
        putImageData: image => frames.push(Array.from(image.data))
    };
    const canvas = { closest: () => null, getContext: () => ctx };
    globalThis.document = {
        getElementById: id => id === 'canvas' ? canvas : stats[id.replace('stat-', '')],
        querySelectorAll: () => saturationStats
    };
    globalThis.CustomEvent = class { constructor(type, options) { this.type = type; this.detail = options.detail; } };
    globalThis.window = { dispatchEvent() {} };
    return { frames, stats, saturationStats };
}

async function play(compressed, mode) {
    const { frames, stats, saturationStats } = createCanvas();
    const types = Uint8Array.from([1, 0, 2, 0, 0, 1, 0, 2]);
    const saturation = Uint8Array.from([2, 0, 3, 0, 0, 8, 0, 1]);
    const plantCounts = [1, 2], grazerCounts = [3, 4], scores = [5, 6];
    const saturationCounts = [[1, 2], [3, 4]];
    let complete;
    const completed = new Promise(resolve => { complete = resolve; });
    const dotNet = { invokeMethodAsync: method => { if (method === 'OnPlaybackComplete') complete(); return Promise.resolve(); } };
    assert.equal(grid.initCanvas('canvas', 2, 2, 1, 0, 0), true);
    grid.startPlayback('canvas', 1, false, mode, 3, dotNet);
    if (compressed) {
        const bytes = gzipSync(Buffer.concat([types, saturation]));
        await grid.enqueueCompressedFrames('canvas', bytes, plantCounts, grazerCounts, scores, saturationCounts, 0);
    } else {
        grid.enqueueFrames('canvas', types, saturation, plantCounts, grazerCounts, scores, saturationCounts, 0);
    }
    grid.completePlayback('canvas');
    await completed;
    grid.dispose('canvas');
    return { frames, stats, saturationStats };
}

for (const mode of ['simple', 'mutation']) {
    test(`compressed frames preserve playback and stats in ${mode} mode`, async () => {
        const expected = await play(false, mode);
        const actual = await play(true, mode);
        assert.equal(actual.frames.length, 2);
        assert.deepEqual(actual, expected);
        assert.equal(actual.stats.step.textContent, 1);
        assert.equal(actual.stats.plants.textContent, 2);
        assert.equal(actual.stats.grazers.textContent, 4);
        assert.equal(actual.stats.score.textContent, 6);
        assert.deepEqual(actual.saturationStats.map(stat => stat.textContent), [2, 4]);
    });
}

test('compressed batches reject malformed data and lengths', async () => {
    createCanvas();
    grid.initCanvas('canvas', 2, 2, 1, 0, 0);
    grid.startPlayback('canvas', 1, false, 'simple', 2, {});
    await assert.rejects(grid.enqueueCompressedFrames('canvas', gzipSync(Buffer.alloc(7)), [1], [1], [1], [], 0), /invalid length/);
    await assert.rejects(grid.enqueueCompressedFrames('canvas', Uint8Array.from([1, 2, 3]), [1], [1], [1], [], 0));
    grid.dispose('canvas');
});

test('feature detection permits the uncompressed fallback', () => {
    const original = globalThis.DecompressionStream;
    try {
        globalThis.DecompressionStream = undefined;
        assert.equal(grid.supportsCompressedFrames(), false);
    } finally {
        globalThis.DecompressionStream = original;
    }
    assert.equal(grid.supportsCompressedFrames(), true);
});
