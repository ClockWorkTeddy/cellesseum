export { initCanvas, startPlayback, enqueueFrames } from '/js/cellgrid.js';
import { enqueueFrames } from '/js/cellgrid.js';
export async function enqueueCompressed(canvasId, bytes, halfLength, plants, grazers, scores, start) {
    const stream = new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip'));
    const data = new Uint8Array(await new Response(stream).arrayBuffer());
    if (data.length !== halfLength * 2) throw new Error('Invalid decompressed length');
    enqueueFrames(canvasId, data.subarray(0, halfLength), data.subarray(halfLength), plants, grazers, scores, [], start);
}
