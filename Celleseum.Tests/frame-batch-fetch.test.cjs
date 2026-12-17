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

    grid.startPlayback('grid', 1000, false, 'simple', 2, { invokeMethodAsync() {} });
    frames.length = 0;
    // Same wire fixture asserted by SparseDeltasMatchBrowserWireFormat in C#.
    body = zlib.gzipSync(Buffer.from([1, 0, 3, 1, 1, 2, 0, 8, 0, 3, 1, 8, 2, 0]));
    const sparseMetrics = await grid.fetchAndEnqueueFrames('grid', 'one-use-token', true, true,
        [1, 1, 2, 2], [0, 0, 0, 0], [0, 0, 0, 0], [], 0, true);
    assert.equal(sparseMetrics.responseBytes, body.length);
    grid.completePlayback('grid');
    grid.pausePlayback('grid');
    for (let i = 0; i < 3; i++) grid.stepPlayback('grid');
    assert.deepEqual(frames, [
        [0xff33bb00, 0x40000000], [0xff33bb00, 0x40000000],
        [0xff33bb00, 0xff33bb00], [0xff33bb00, 0xff33bb00]
    ]);

    status = 404;
    await assert.rejects(() => grid.fetchAndEnqueueFrames('grid', 'one-use-token', false, false, [1], [1], [0], [], 0), /HTTP 404/);
    status = 200;
    body = Buffer.from([0]);
    await assert.rejects(() => grid.fetchAndEnqueueFrames('grid', 'one-use-token', false, false, [1], [1], [0], [], 0), /invalid length/);
});

test('sparse decoder handles long runs, literals, and rejects malformed batches', async () => {
    const grid = await loadGrid();
    const unchanged = new Uint8Array(303);
    unchanged.set([216, 4, 0], 300);
    const longRuns = Buffer.concat([unchanged, unchanged]);
    assert.deepEqual(grid.decodeSparseDeltas(longRuns, 300, 3), new Uint8Array(1800));

    const literalArray = Buffer.from([7, 0, 130, 1, ...new Array(130).fill(255), 69, 0]);
    const decoded = grid.decodeSparseDeltas(Buffer.concat([literalArray, literalArray]), 1, 200);
    const expected = new Uint8Array(400);
    expected[0] = expected[200] = 7;
    expected.fill(255, 1, 131);
    expected.fill(255, 201, 331);
    assert.deepEqual(decoded, expected);
    assert.deepEqual(grid.decodeSparseDeltas(Uint8Array.from([1, 2, 3, 4]), 2, 1), Uint8Array.from([1, 2, 3, 4]));

    const fixture = Uint8Array.from([1, 0, 3, 1, 1, 2, 0, 8, 0, 3, 1, 8, 2, 0]);
    for (let length = 0; length < fixture.length; length++) {
        assert.throws(() => grid.decodeSparseDeltas(fixture.subarray(0, length), 2, 4), /sparse/i);
    }
    assert.throws(() => grid.decodeSparseDeltas(Buffer.concat([fixture, Buffer.from([0])]), 2, 4), /Trailing/);
    for (const invalid of [[1, 0, 0], [1, 3, 0], [1, 0, 2, 9], [1, 255, 255, 255, 255, 127]]) {
        assert.throws(() => grid.decodeSparseDeltas(Uint8Array.from(invalid), 1, 3), /sparse/i);
    }
    assert.throws(() => grid.decodeSparseDeltas(fixture, 0, 4), /dimensions/);
});

test('copy button writes the full timing summary and reports clipboard failures', async t => {
    const grid = await loadGrid();
    const navigatorDescriptor = Object.getOwnPropertyDescriptor(global, 'navigator');
    t.after(() => {
        if (navigatorDescriptor) Object.defineProperty(global, 'navigator', navigatorDescriptor);
        else delete global.navigator;
    });
    const summary = 'Frames: 1000 / 1000\nBatch 1: 123 bytes, fetch 20 ms';
    const button = { dataset: { timings: summary }, title: 'Copy transfer timings' };
    let copied;
    Object.defineProperty(global, 'navigator', {
        configurable: true,
        value: { clipboard: { writeText: async text => { copied = text; } } }
    });
    await grid.copyTransferTimingsToClipboard(button);
    assert.equal(copied, summary);
    assert.equal(button.title, 'Transfer timings copied');

    const failure = new Error('Permission denied');
    navigator.clipboard.writeText = async () => { throw failure; };
    const log = t.mock.method(console, 'error', () => {});
    global.window.alert = () => {};
    t.after(() => { delete global.window.alert; });
    const alert = t.mock.method(global.window, 'alert', () => {});
    await grid.copyTransferTimingsToClipboard(button);
    assert.equal(log.mock.calls[0].arguments[1], failure);
    assert.match(alert.mock.calls[0].arguments[0], /Could not copy transfer timings/);
});
