/**
 * Canvas-based cell grid renderer.
 * Replaces thousands of DOM elements with a single <canvas>.
 *
 * Every cell has a uniform gap, but only every lineEvery-th gap
 * is drawn as a visible grid line. The rest match the background.
 */

const grids = new Map();

function hueToRgbWord(hueDegrees) {
    const h = ((hueDegrees % 360) + 360) % 360;
    const c = 1;
    const x = c * (1 - Math.abs(((h / 60) % 2) - 1));

    let r1 = 0;
    let g1 = 0;
    let b1 = 0;

    if (h < 60) {
        r1 = c; g1 = x;
    } else if (h < 120) {
        r1 = x; g1 = c;
    } else if (h < 180) {
        g1 = c; b1 = x;
    } else if (h < 240) {
        g1 = x; b1 = c;
    } else if (h < 300) {
        r1 = x; b1 = c;
    } else {
        r1 = c; b1 = x;
    }

    const r = Math.round(r1 * 255);
    const g = Math.round(g1 * 255);
    const b = Math.round(b1 * 255);

    // little-endian RGBA: byte order R,G,B,A → Uint32 = A<<24 | B<<16 | G<<8 | R
    return ((255 << 24) | (b << 16) | (g << 8) | r) >>> 0;
}

function buildMutationPalette(maxGeneration) {
    const generationCount = Math.max(1, Number(maxGeneration) | 0) + 1;
    const sections = generationCount + 1; // generations + 2 slots including plant anchor
    const sectionAngle = 360 / sections;
    const palette = new Uint32Array(generationCount);

    for (let generation = 0; generation < generationCount; generation++) {
        const hue = 120 - sectionAngle * (generation + 1);
        palette[generation] = hueToRgbWord(hue);
    }

    return palette;
}

export async function copyTransferTimingsToClipboard(button) {
    try {
        await navigator.clipboard.writeText(button.dataset.timings);
        button.title = "Transfer timings copied";
    } catch (error) {
        console.error("Failed to copy transfer timings", error);
        window.alert("Could not copy transfer timings. Allow clipboard access and use HTTPS or localhost, then try again.");
    }
}

export function initCanvas(canvasId, gridWidth, gridHeight, cellSize, gap, lineEvery) {
    // Keep clipboard access in the browser click gesture, including on Safari.
    window.copyTransferTimingsToClipboard = copyTransferTimingsToClipboard;
    const canvas = document.getElementById(canvasId);
    if (!canvas) return false;

    const step = cellSize + gap;
    const totalWidth  = gridWidth  * step + gap;
    const totalHeight = gridHeight * step + gap;
    canvas.width  = totalWidth;
    canvas.height = totalHeight;

    const card = canvas.closest('.card');
    if (card) {
        const maxCardWidth = 600;
        const cardPadding = 25;
        const targetCardWidth = Math.max(maxCardWidth, totalWidth + (cardPadding * 2));

        card.style.boxSizing = 'border-box';
        card.style.padding = `${cardPadding}px`;
        card.style.width = `${targetCardWidth}px`;
        card.style.maxWidth = `${targetCardWidth}px`;
    }

    const ctx = canvas.getContext("2d");
    const config = { gridWidth, gridHeight, cellSize, gap, lineEvery, step, totalWidth, totalHeight, ctx };
    grids.set(canvasId, config);

    drawEmpty(config);
    return true;
}

export function drawFrame(canvasId, frameData, saturationData, mode = "simple", mutationPalette = null) {
    const config = grids.get(canvasId);
    if (!config) return;

    const { gridWidth, gridHeight, cellSize, gap, step, totalWidth, totalHeight, ctx } = config;
    const cellCount = gridWidth * gridHeight;

    // Allocate once, reuse every frame
    if (!config.imageData) {
        config.imageData = ctx.createImageData(totalWidth, totalHeight);
        config.pixels32  = new Uint32Array(config.imageData.data.buffer);
        config.drawn     = new Uint8Array(cellCount); // tracks grazer cells already painted
    }
    const pixels32 = config.pixels32;
    const drawn    = config.drawn;

    // little-endian RGBA words
    const sepColor32 = 0x1AFFFFFF; // rgba(255,255,255,26) — separator lines
    const bgColor32  = 0x40000000; // rgba(0,0,0,64)       — empty cells

    // Fill entire canvas with separator colour; cell pixels are painted over below.
    pixels32.fill(gap > 0 ? sepColor32 : bgColor32);

    // Reset per-frame drawn flags
    drawn.fill(0);

    for (let i = 0; i < cellCount; i++) {
        const cellType = frameData[i] || 0;

        // Skip grazer cells already covered by a 2×2 block painted from its top-left
        if (cellType === 2 && drawn[i]) continue;

        const col = i % gridWidth;
        const row = (i - col) / gridWidth;
        const px  = gap + col * step;
        const py  = gap + row * step;

        if (cellType === 2) {
            const saturation = (saturationData[i] || 0) & 0xFF;
            const color32 = mode === "mutation"
                ? mutationPalette[Math.min(mutationPalette.length - 1, saturation)]
                : 0xFFCC44FF; // rgba(255,68,204,255) complementary to plant green


            // Detect top-left corner of a 2×2 grazer block.
            // Paint the whole block solid (covers internal gap) so the grazer
            // looks like one piece. Borders toward other grazers are untouched.
            const rIdx = i + 1;
            const bIdx = i + gridWidth;
            const dIdx = i + gridWidth + 1;

            if (col + 1 < gridWidth && row + 1 < gridHeight &&
                (frameData[rIdx] || 0) === 2 &&
                (frameData[bIdx] || 0) === 2 &&
                (frameData[dIdx] || 0) === 2) {

                const blockSize = 2 * cellSize + gap; // covers 2 cells + the gap between them
                for (let dy = 0; dy < blockSize; dy++) {
                    const rowBase = (py + dy) * totalWidth + px;
                    for (let dx = 0; dx < blockSize; dx++) {
                        pixels32[rowBase + dx] = color32;
                    }
                }
                drawn[i] = drawn[rIdx] = drawn[bIdx] = drawn[dIdx] = 1;

            } else {
                // Orphan / edge grazer cell — paint as single cell
                for (let dy = 0; dy < cellSize; dy++) {
                    const rowBase = (py + dy) * totalWidth + px;
                    for (let dx = 0; dx < cellSize; dx++) {
                        pixels32[rowBase + dx] = color32;
                    }
                }
            }

        } else if (cellType === 1) {
            // Plant: rgba(0,187,51,alpha) — saturation 0-8 → alpha 0-255
            const sat    = saturationData[i] || 0;
            const alpha  = sat >= 8 ? 255 : Math.round((sat / 8) * 255);
            const color32 = ((alpha << 24) | (51 << 16) | (187 << 8)) >>> 0;
            for (let dy = 0; dy < cellSize; dy++) {
                const rowBase = (py + dy) * totalWidth + px;
                for (let dx = 0; dx < cellSize; dx++) {
                    pixels32[rowBase + dx] = color32;
                }
            }

        } else {
            // Empty cell: overwrite separator colour at this cell's position
            for (let dy = 0; dy < cellSize; dy++) {
                const rowBase = (py + dy) * totalWidth + px;
                for (let dx = 0; dx < cellSize; dx++) {
                    pixels32[rowBase + dx] = bgColor32;
                }
            }
        }
    }

    // One GPU upload per frame
    ctx.putImageData(config.imageData, 0, 0);
}

function drawEmpty(config) {
    const { totalWidth, totalHeight, ctx } = config;

    // Fill with empty-cell color
    ctx.fillStyle = "rgba(0,0,0,0.25)";
    ctx.fillRect(0, 0, totalWidth, totalHeight);
}

const players = new Map();

export function startPlayback(canvasId, delay, dynamicDelay, mode, generations, dotNetRef) {
    players.set(canvasId, {
        baseDelay: delay,
        dynamicDelay,
        mode,
        mutationPalette: buildMutationPalette(generations),
        dotNetRef,
        queue: [],
        currentBatch: null,
        frameInBatch: 0,
        isPlaying: false,
        isPaused: false,
        isCompleted: false,
        isBuffering: true,
        hasNotifiedStart: false,
        timerId: null,
        lastFrameIndex: -1
    });
}

export function supportsCompressedFrames() {
    return typeof DecompressionStream === "function";
}

export function setTransferStage(message) {
    const stage = document.getElementById("transfer-stage");
    if (stage) stage.textContent = message;
}

export function decodeSparseDeltas(encoded, cellCount, frameCount) {
    if (!Number.isSafeInteger(cellCount) || cellCount <= 0 || !Number.isSafeInteger(frameCount) || frameCount <= 0) {
        throw new Error("Invalid sparse frame dimensions.");
    }
    const arrayLength = cellCount * frameCount;
    const decoded = new Uint8Array(arrayLength * 2);
    let source = 0;
    function readLength() {
        let length = 0;
        let factor = 1;
        for (let i = 0; i < 5; i++) {
            if (source >= encoded.length) throw new Error("Truncated sparse frame batch.");
            const value = encoded[source++];
            length += (value & 127) * factor;
            if (length > 2147483647) throw new Error("Invalid sparse run length.");
            if (value < 128) return length;
            factor *= 128;
        }
        throw new Error("Invalid sparse run length.");
    }
    for (const base of [0, arrayLength]) {
        if (source + cellCount > encoded.length) throw new Error("Truncated sparse first frame.");
        decoded.set(encoded.subarray(source, source + cellCount), base);
        source += cellCount;
        let target = base + cellCount;
        const end = base + arrayLength;
        while (target < end) {
            const zeros = readLength();
            const literals = readLength();
            if (zeros + literals === 0 || zeros + literals > end - target || source + literals > encoded.length) {
                throw new Error("Invalid sparse frame run.");
            }
            target += zeros;
            decoded.set(encoded.subarray(source, source + literals), target);
            source += literals;
            target += literals;
        }
    }
    if (source !== encoded.length) throw new Error("Trailing sparse frame data.");
    return decoded;
}

export async function enqueueCompressedFrames(canvasId, compressed, plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame, deltaEncoded = false, sparseEncoded = false) {
    const config = grids.get(canvasId);
    if (!config || !players.has(canvasId)) {
        throw new Error("Cannot enqueue frames before playback is initialized.");
    }

    setTransferStage("Processing batch in browser...");
    await new Promise(resolve => setTimeout(resolve, 0));
    const processingStarted = performance.now();
    const stream = new Blob([compressed]).stream().pipeThrough(new DecompressionStream("gzip"));
    let bytes = new Uint8Array(await new Response(stream).arrayBuffer());
    const cellCount = config.gridWidth * config.gridHeight;
    const arrayLength = plantCounts.length * cellCount;
    if (sparseEncoded) {
        if (!deltaEncoded) throw new Error("Sparse batches require delta encoding.");
        bytes = decodeSparseDeltas(bytes, cellCount, plantCounts.length);
    }
    if (bytes.length !== arrayLength * 2) {
        throw new Error("Decompressed frame batch has an invalid length.");
    }

    if (deltaEncoded) {
        if (cellCount % 4 === 0) {
            const words = new Uint32Array(bytes.buffer, bytes.byteOffset, bytes.byteLength / 4);
            const frameWords = cellCount / 4;
            const arrayWords = arrayLength / 4;
            for (const base of [0, arrayWords]) {
                for (let i = base + frameWords; i < base + arrayWords; i++) {
                    words[i] ^= words[i - frameWords];
                }
            }
        } else {
            for (const base of [0, arrayLength]) {
                for (let i = base + cellCount; i < base + arrayLength; i++) {
                    bytes[i] ^= bytes[i - cellCount];
                }
            }
        }
    }

    enqueueFrames(canvasId, bytes.subarray(0, arrayLength), bytes.subarray(arrayLength),
        plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame);
    return performance.now() - processingStarted;
}

export async function fetchAndEnqueueFrames(canvasId, token, compressed, deltaEncoded, plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame, sparseEncoded = false) {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 55000);
    let bytes;
    const fetchStarted = performance.now();
    try {
        const response = await fetch(new URL("playback/batch", document.baseURI), {
            headers: { "X-Frame-Batch-Token": token },
            cache: "no-store",
            signal: controller.signal
        });
        if (!response.ok) throw new Error(`Frame batch request failed: HTTP ${response.status}`);
        bytes = new Uint8Array(await response.arrayBuffer());
    } finally {
        clearTimeout(timeout);
    }
    const fetchMilliseconds = performance.now() - fetchStarted;

    let browserMilliseconds;
    if (compressed) {
        browserMilliseconds = await enqueueCompressedFrames(canvasId, bytes, plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame, deltaEncoded, sparseEncoded);
    } else {
        const config = grids.get(canvasId);
        if (!config || !players.has(canvasId)) throw new Error("Cannot enqueue frames before playback is initialized.");
        const arrayLength = plantCounts.length * config.gridWidth * config.gridHeight;
        if (bytes.length !== arrayLength * 2) throw new Error("Frame batch has an invalid length.");
        browserMilliseconds = await enqueueFramesWithStage(canvasId, bytes.subarray(0, arrayLength), bytes.subarray(arrayLength),
            plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame);
    }

    return { fetchMilliseconds, responseBytes: bytes.byteLength, browserMilliseconds };
}

export async function enqueueFramesWithStage(canvasId, allTypes, allSaturation, plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame) {
    setTransferStage("Processing batch in browser...");
    await new Promise(resolve => setTimeout(resolve, 0));
    const processingStarted = performance.now();
    enqueueFrames(canvasId, allTypes, allSaturation, plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame);
    return performance.now() - processingStarted;
}

export function enqueueFrames(canvasId, allTypes, allSaturation, plantCounts, grazerCounts, score, grazerSaturationCounts, startFrame) {
    const config = grids.get(canvasId);
    const player = players.get(canvasId);
    if (!config || !player) return;

    const frameCount = plantCounts.length;
    const lastFrameInBatch = startFrame + frameCount - 1;

    player.queue.push({
        allTypes,
        allSaturation,
        plantCounts,
        grazerCounts,
        score,
        grazerSaturationCounts,
        startFrame,
        frameCount,
        cellCount: config.gridWidth * config.gridHeight
    });

    // Track the highest frame index seen
    if (lastFrameInBatch > player.lastFrameIndex) {
        player.lastFrameIndex = lastFrameInBatch;
    }

    if (!player.isBuffering && !player.isPaused && !player.isPlaying) {
        player.isPlaying = true;
        tickPlayer(canvasId);
    }
}

export function completePlayback(canvasId) {
    const player = players.get(canvasId);
    if (!player) return;

    player.isCompleted = true;
    player.isBuffering = false;

    if (!player.isPaused && !player.isPlaying && (player.currentBatch || player.queue.length > 0)) {
        player.isPlaying = true;
        tickPlayer(canvasId);
        return;
    }

    if (!player.isPlaying && player.queue.length === 0 && !player.currentBatch) {
        player.dotNetRef.invokeMethodAsync("OnPlaybackComplete");
    }
}

export function storePlotData(canvasId, frames) {
    // Store plot data directly in the plots Map for later finalization
    // This bypasses any component render delays
    if (!window.__celleseum_plots) {
        window.__celleseum_plots = {};
    }
    window.__celleseum_plots[canvasId] = frames;
}

export async function finalizePlots(canvasIds) {
    // Give Blazor time to render any pending plot updates before we finalize
    // This is critical because plot component updates can be coalesced by Blazor's render scheduler
    await new Promise(resolve => setTimeout(resolve, 150));

    // Push stored plot data if available
    if (window.__celleseum_plots) {
        try {
            const plotModule = await import('./plot.js');
            for (const canvasId of canvasIds) {
                if (window.__celleseum_plots[canvasId]) {
                    plotModule.pushFrames(canvasId, window.__celleseum_plots[canvasId]);
                }
            }
        } catch (e) {
            console.warn('Error pushing stored plot data:', e);
        }
    }

    // Dispatch event to all plot canvases to show all available data
    // Each plot will handle this event and redraw with all its data
    window.dispatchEvent(new CustomEvent('celleseum:showAllPlots', { detail: { canvasIds } }));
}

function tickPlayer(canvasId) {
    const config = grids.get(canvasId);
    const player = players.get(canvasId);
    if (!config || !player) return;

    // Resolve stat elements once and cache them on the player object
    if (!player.statEls) {
        const saturationEls = Array.from(document.querySelectorAll('[id^="stat-grazer-"]'))
            .sort((a, b) => {
                const aIndex = Number.parseInt(a.id.replace('stat-grazer-', ''), 10);
                const bIndex = Number.parseInt(b.id.replace('stat-grazer-', ''), 10);
                return aIndex - bIndex;
            });

        player.statEls = {
            step:       document.getElementById('stat-step'),
            plant:      document.getElementById('stat-plants'),
            grazer:     document.getElementById('stat-grazers'),
            score:      document.getElementById('stat-score'),
            saturation: saturationEls,
        };
    }
    const { step: stepEl, plant: plantEl, grazer: grazerEl, score: scoreEl, saturation: saturationEls } = player.statEls;

    if (!player.currentBatch) {
        player.currentBatch = player.queue.shift() || null;
        player.frameInBatch = 0;
    }

    if (!player.currentBatch) {
        player.isPlaying = false;
        if (player.isCompleted) {
            // Dispatch a final frame event before notifying completion.
            setTimeout(() => {
                if (player.lastFrameIndex >= 0) {
                    window.dispatchEvent(new CustomEvent('celleseum:frame', { detail: { frame: player.lastFrameIndex } }));
                }
                player.dotNetRef.invokeMethodAsync("OnPlaybackComplete");
            }, 200);
        }
        return;
    }

    const batch = player.currentBatch;
    const frame = player.frameInBatch;
    const offset = frame * batch.cellCount;
    const types = batch.allTypes.subarray(offset, offset + batch.cellCount);
    const saturation = batch.allSaturation.subarray(offset, offset + batch.cellCount);

    drawFrame(canvasId, types, saturation, player.mode, player.mutationPalette);

    if (!player.hasNotifiedStart) {
        player.hasNotifiedStart = true;
        player.dotNetRef.invokeMethodAsync("OnPlaybackStarted");
    }

    const absoluteFrame = batch.startFrame + frame;
    window.dispatchEvent(new CustomEvent('celleseum:frame', { detail: { frame: absoluteFrame } }));

    if (stepEl) stepEl.textContent = absoluteFrame;
    if (plantEl) plantEl.textContent = batch.plantCounts[frame];
    if (grazerEl) grazerEl.textContent = batch.grazerCounts[frame];
    if (scoreEl) scoreEl.textContent = batch.score[frame];

    for (let s = 0; s < saturationEls.length; s++) {
        const saturationEl = saturationEls[s];
        if (!saturationEl) continue;

        const saturationSeries = batch.grazerSaturationCounts?.[s];
        const saturationCount = Array.isArray(saturationSeries) && frame < saturationSeries.length
            ? saturationSeries[frame]
            : 0;
        saturationEl.textContent = saturationCount;
    }

    player.frameInBatch++;
    if (player.frameInBatch >= batch.frameCount) {
        player.currentBatch = null;
        player.frameInBatch = 0;
    }

    const grazerCount = batch.grazerCounts[frame] || 1;
    let frameDelay;
    if (player.dynamicDelay) {
        const maxGrazers = config.gridWidth * config.gridHeight / 100;
        const t = Math.min(1, Math.max(0, (grazerCount - 1) / Math.max(1, maxGrazers - 1)));
        frameDelay = Math.round(player.baseDelay + t * (15 - player.baseDelay));
    } else {
        frameDelay = player.baseDelay;
    }
    player.timerId = setTimeout(() => tickPlayer(canvasId), frameDelay);
}

export function pausePlayback(canvasId) {
    const player = players.get(canvasId);
    if (!player) return;
    if (player.timerId) {
        clearTimeout(player.timerId);
        player.timerId = null;
    }
    player.isPaused = true;
    player.isPlaying = false;
}

export function resumePlayback(canvasId) {
    const player = players.get(canvasId);
    if (!player || !player.isPaused) return;
    player.isPaused = false;
    player.isPlaying = true;
    tickPlayer(canvasId);
}

export function stepPlayback(canvasId) {
    const player = players.get(canvasId);
    if (!player || !player.isPaused) return;
    tickPlayer(canvasId);
    // tickPlayer scheduled the next tick — cancel it so only one frame advances
    if (player.timerId) {
        clearTimeout(player.timerId);
        player.timerId = null;
    }
}

export async function downloadFileFromStream(fileName, contentStreamReference) {
    const arrayBuffer = await contentStreamReference.arrayBuffer();
    const blob = new Blob([arrayBuffer], { type: "application/x-msgpack" });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = fileName;
    anchor.click();
    URL.revokeObjectURL(url);
}

export function dispose(canvasId) {
    const player = players.get(canvasId);
    if (player?.timerId) {
        clearTimeout(player.timerId);
    }

    players.delete(canvasId);
    grids.delete(canvasId);
}