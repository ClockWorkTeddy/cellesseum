const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');

async function loadGrid() {
    const source = fs.readFileSync(path.join(__dirname, '..', 'Celleseum.Web', 'wwwroot', 'js', 'cellgrid.js'));
    return import('data:text/javascript;base64,' + source.toString('base64'));
}

test('HTTP batch fetch handles gzip deltas, plain frames, and request failures', async () => {
    const frames = [];
    const context = {
        fillRect() {},
        createImageData: (width, height) => ({ data: new Uint8ClampedArray(width * height * 4) }),
        putImageData: image => frames.push(Array.from(new Uint32Array(image.data.buffer)))
    };
    const canvas = { closest: () => null, getContext: () => context };
    global.document = {
        baseURI: 'http://localhost/app/',
        getElementById: id => id === 'grid' ? canvas : null,
        querySelectorAll: () => []
    };
    global.window = { dispatchEvent() {} };
    global.CustomEvent = class { constructor(type, options) { this.type = type; this.detail = options.detail; } };
    const grid = await loadGrid();
    assert.equal(grid.initCanvas('grid', 2, 1, 1, 0, 0), true);
    grid.startPlayback('grid', 1000, false, 'simple', 2, { invokeMethodAsync() {} });

    const encoded = Buffer.from([1, 0, 1, 1, 8, 0, 8, 8]);
    let body = zlib.gzipSync(encoded);
    let status = 200;
    global.fetch = async (url, options) => {
        assert.equal(url.href, 'http://localhost/app/playback/batch');
        assert.equal(options.headers['X-Frame-Batch-Token'], 'one-use-token');
        assert.equal(options.cache, 'no-store');
        return new Response(body, { status });
    };

    const compressedMetrics = await grid.fetchAndEnqueueFrames('grid', 'one-use-token', true, true, [1, 2], [1, 1], [0, 0], [], 0);
    assert.equal(compressedMetrics.responseBytes, body.length);
    assert.ok(compressedMetrics.fetchMilliseconds >= 0);
    assert.ok(compressedMetrics.browserMilliseconds >= 0);
    grid.completePlayback('grid');
    grid.pausePlayback('grid');
    grid.stepPlayback('grid');
    assert.deepEqual(frames, [[0xff33bb00, 0x40000000], [0x40000000, 0xff33bb00]]);

    grid.startPlayback('grid', 1000, false, 'simple', 2, { invokeMethodAsync() {} });
    frames.length = 0;
    body = Buffer.from([0, 1, 0, 8]);
    const plainMetrics = await grid.fetchAndEnqueueFrames('grid', 'one-use-token', false, false, [1], [1], [0], [], 0);
    assert.equal(plainMetrics.responseBytes, body.length);
    assert.ok(plainMetrics.fetchMilliseconds >= 0);
    assert.ok(plainMetrics.browserMilliseconds >= 0);
    grid.completePlayback('grid');
    grid.pausePlayback('grid');
    assert.deepEqual(frames, [[0x40000000, 0xff33bb00]]);

    status = 404;
    await assert.rejects(() => grid.fetchAndEnqueueFrames('grid', 'one-use-token', false, false, [1], [1], [0], [], 0), /HTTP 404/);
    status = 200;
    body = Buffer.from([0]);
    await assert.rejects(() => grid.fetchAndEnqueueFrames('grid', 'one-use-token', false, false, [1], [1], [0], [], 0), /invalid length/);
});
