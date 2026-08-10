/**
 * Generates src/icons.ts - the base64 PNGs used by the presets and feedbacks.
 *
 * Run with `npm run icons`. The output is committed, so this only needs to run
 * when the artwork changes; Companion never executes it.
 *
 * Two kinds of art are produced:
 *
 *  - Control glyphs (mic, camera, hand, door, sync) are drawn here as flat
 *    white silhouettes with an alpha channel, so Companion composites them over
 *    whatever the feedback sets as bgcolor. That is what lets one icon read
 *    correctly on both green and red.
 *  - Reaction frames are resampled from Noto Emoji (Apache-2.0) and animated by
 *    transforming each frame, since the emoji artwork is far more recognisable
 *    at 72px than anything hand-drawn.
 */

import { deflateSync, inflateSync } from 'node:zlib'
import { mkdirSync, existsSync, readFileSync, writeFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const HERE = dirname(fileURLToPath(import.meta.url))
const EMOJI_CACHE = join(HERE, 'emoji-src')
const OUT_FILE = join(HERE, '..', 'src', 'icons.ts')

/** Final button image size. Matches a Stream Deck key, and Companion scales from here. */
const SIZE = 72
/** Supersampling factor. Everything is drawn at SIZE*SS and box-filtered down, which is where the antialiasing comes from. */
const SS = 4
const HI = SIZE * SS

const FRAMES = 8

// ---------------------------------------------------------------------------
// PNG encode / decode
// ---------------------------------------------------------------------------

const CRC_TABLE = (() => {
	const table = new Int32Array(256)
	for (let n = 0; n < 256; n++) {
		let c = n
		for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1
		table[n] = c
	}
	return table
})()

function crc32(buf) {
	let c = 0xffffffff
	for (let i = 0; i < buf.length; i++) c = CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >>> 8)
	return (c ^ 0xffffffff) >>> 0
}

function chunk(type, data) {
	const len = Buffer.alloc(4)
	len.writeUInt32BE(data.length)
	const body = Buffer.concat([Buffer.from(type, 'ascii'), data])
	const crc = Buffer.alloc(4)
	crc.writeUInt32BE(crc32(body))
	return Buffer.concat([len, body, crc])
}

/** Encodes an RGBA buffer as an 8-bit truecolour-with-alpha PNG. */
function encodePng(rgba, width, height) {
	const ihdr = Buffer.alloc(13)
	ihdr.writeUInt32BE(width, 0)
	ihdr.writeUInt32BE(height, 4)
	ihdr[8] = 8 // bit depth
	ihdr[9] = 6 // colour type: RGBA
	// 10-12: compression, filter, interlace - all 0

	// Filter type 0 (none) per scanline. The art is small and mostly flat, so
	// deflate does the heavy lifting and smarter filters buy little.
	const stride = width * 4
	const raw = Buffer.alloc((stride + 1) * height)
	for (let y = 0; y < height; y++) {
		raw[y * (stride + 1)] = 0
		rgba.copy(raw, y * (stride + 1) + 1, y * stride, (y + 1) * stride)
	}

	return Buffer.concat([
		Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
		chunk('IHDR', ihdr),
		chunk('IDAT', deflateSync(raw, { level: 9 })),
		chunk('IEND', Buffer.alloc(0)),
	])
}

/** Decodes an 8-bit RGBA, non-interlaced PNG. Enough for the Noto emoji files. */
function decodePng(buf) {
	let pos = 8
	let width = 0
	let height = 0
	const idat = []

	while (pos < buf.length) {
		const len = buf.readUInt32BE(pos)
		const type = buf.toString('ascii', pos + 4, pos + 8)
		const data = buf.subarray(pos + 8, pos + 8 + len)

		if (type === 'IHDR') {
			width = data.readUInt32BE(0)
			height = data.readUInt32BE(4)
			if (data[8] !== 8 || data[9] !== 6 || data[12] !== 0) {
				throw new Error(`unsupported PNG: depth=${data[8]} colour=${data[9]} interlace=${data[12]}`)
			}
		} else if (type === 'IDAT') {
			idat.push(data)
		} else if (type === 'IEND') {
			break
		}
		pos += len + 12
	}

	const raw = inflateSync(Buffer.concat(idat))
	const stride = width * 4
	const out = Buffer.alloc(stride * height)

	// Undo the per-scanline filters (PNG spec 9.2).
	for (let y = 0; y < height; y++) {
		const filter = raw[y * (stride + 1)]
		const src = y * (stride + 1) + 1
		const dst = y * stride
		for (let x = 0; x < stride; x++) {
			const rawByte = raw[src + x]
			const a = x >= 4 ? out[dst + x - 4] : 0
			const b = y > 0 ? out[dst - stride + x] : 0
			const c = x >= 4 && y > 0 ? out[dst - stride + x - 4] : 0
			let value
			switch (filter) {
				case 0:
					value = rawByte
					break
				case 1:
					value = rawByte + a
					break
				case 2:
					value = rawByte + b
					break
				case 3:
					value = rawByte + ((a + b) >> 1)
					break
				case 4: {
					const p = a + b - c
					const pa = Math.abs(p - a)
					const pb = Math.abs(p - b)
					const pc = Math.abs(p - c)
					value = rawByte + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c)
					break
				}
				default:
					throw new Error(`bad filter ${filter} on row ${y}`)
			}
			out[dst + x] = value & 0xff
		}
	}

	return { width, height, data: out }
}

// ---------------------------------------------------------------------------
// Silhouette drawing
// ---------------------------------------------------------------------------

/**
 * A coverage mask at supersampled resolution. Shapes are filled by predicate
 * rather than scan-converted - at 288x288 the brute force is irrelevant, and it
 * keeps the shape definitions readable.
 */
class Mask {
	constructor() {
		this.data = new Uint8Array(HI * HI)
	}

	/** Fills where `test(x, y)` holds, in final-image coordinates. */
	fill(test, bounds, value = 255) {
		const x0 = Math.max(0, Math.floor(bounds[0] * SS))
		const y0 = Math.max(0, Math.floor(bounds[1] * SS))
		const x1 = Math.min(HI, Math.ceil(bounds[2] * SS))
		const y1 = Math.min(HI, Math.ceil(bounds[3] * SS))
		for (let py = y0; py < y1; py++) {
			const y = (py + 0.5) / SS
			for (let px = x0; px < x1; px++) {
				const x = (px + 0.5) / SS
				if (test(x, y)) this.data[py * HI + px] = value
			}
		}
	}

	/** Clears coverage - used to punch the gap a "slash" needs to read over a glyph. */
	erase(test, bounds) {
		this.fill(test, bounds, 0)
	}

	roundRect(x, y, w, h, r, value = 255) {
		const rr = Math.min(r, w / 2, h / 2)
		this.fill(
			(px, py) => {
				const dx = Math.max(x + rr - px, 0, px - (x + w - rr))
				const dy = Math.max(y + rr - py, 0, py - (y + h - rr))
				return dx * dx + dy * dy <= rr * rr
			},
			[x, y, x + w, y + h],
			value,
		)
	}

	circle(cx, cy, r, value = 255) {
		this.fill((x, y) => (x - cx) ** 2 + (y - cy) ** 2 <= r * r, [cx - r, cy - r, cx + r, cy + r], value)
	}

	/** Stroked segment with round caps. */
	line(x1, y1, x2, y2, thickness, value = 255) {
		const t = thickness / 2
		const dx = x2 - x1
		const dy = y2 - y1
		const lenSq = dx * dx + dy * dy || 1
		this.fill(
			(x, y) => {
				let u = ((x - x1) * dx + (y - y1) * dy) / lenSq
				u = Math.max(0, Math.min(1, u))
				return (x - (x1 + u * dx)) ** 2 + (y - (y1 + u * dy)) ** 2 <= t * t
			},
			[Math.min(x1, x2) - t, Math.min(y1, y2) - t, Math.max(x1, x2) + t, Math.max(y1, y2) + t],
			value,
		)
	}

	/** Annular sector, angles in degrees, 0 = east, clockwise on screen. */
	arc(cx, cy, radius, thickness, startDeg, endDeg, value = 255) {
		const inner = radius - thickness / 2
		const outer = radius + thickness / 2
		const start = (startDeg * Math.PI) / 180
		const end = (endDeg * Math.PI) / 180
		this.fill(
			(x, y) => {
				const d = Math.hypot(x - cx, y - cy)
				if (d < inner || d > outer) return false
				let a = Math.atan2(y - cy, x - cx)
				while (a < start) a += Math.PI * 2
				return a <= end
			},
			[cx - outer, cy - outer, cx + outer, cy + outer],
			value,
		)
	}

	polygon(points, value = 255) {
		const xs = points.map((p) => p[0])
		const ys = points.map((p) => p[1])
		this.fill(
			(x, y) => {
				let inside = false
				for (let i = 0, j = points.length - 1; i < points.length; j = i++) {
					const [xi, yi] = points[i]
					const [xj, yj] = points[j]
					if (yi > y !== yj > y && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside
				}
				return inside
			},
			[Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)],
			value,
		)
	}

	/** Box-filters down to SIZE and tints the result a flat colour. */
	toRgba([r, g, b] = [255, 255, 255]) {
		const out = Buffer.alloc(SIZE * SIZE * 4)
		const area = SS * SS
		for (let y = 0; y < SIZE; y++) {
			for (let x = 0; x < SIZE; x++) {
				let sum = 0
				for (let sy = 0; sy < SS; sy++) {
					const row = (y * SS + sy) * HI + x * SS
					for (let sx = 0; sx < SS; sx++) sum += this.data[row + sx]
				}
				const i = (y * SIZE + x) * 4
				out[i] = r
				out[i + 1] = g
				out[i + 2] = b
				out[i + 3] = Math.round(sum / area)
			}
		}
		return out
	}
}

// Glyphs are centred on (36, 30), leaving the bottom ~14px clear for the
// button's text label.
const CX = 36
const CY = 30

/**
 * Punches a transparent gap, then strokes the white bar inside it.
 *
 * The gap is only a little wider than the bar: at 72px a generous gap chews
 * through the glyph underneath and leaves disconnected fragments rather than a
 * recognisable mic or camera.
 */
function slash(mask, x1, y1, x2, y2) {
	mask.erase(
		(x, y) => {
			const dx = x2 - x1
			const dy = y2 - y1
			const lenSq = dx * dx + dy * dy
			let u = ((x - x1) * dx + (y - y1) * dy) / lenSq
			u = Math.max(0, Math.min(1, u))
			return (x - (x1 + u * dx)) ** 2 + (y - (y1 + u * dy)) ** 2 <= 4.6 ** 2
		},
		[0, 0, SIZE, SIZE],
	)
	mask.line(x1, y1, x2, y2, 5)
}

function drawMic(muted) {
	const mask = new Mask()
	// Capsule head.
	mask.roundRect(CX - 7, CY - 21, 14, 26, 7)
	// Cradle and stand.
	mask.arc(CX, CY + 1, 13, 4.5, 0, 180)
	mask.line(CX, CY + 14, CX, CY + 21, 4.5)
	mask.line(CX - 8, CY + 21, CX + 8, CY + 21, 4.5)
	if (muted) slash(mask, CX - 17, CY - 20, CX + 17, CY + 20)
	return mask
}

function drawCamera(off) {
	const mask = new Mask()
	// Body plus the lens nub, i.e. the standard video-camera silhouette.
	mask.roundRect(CX - 20, CY - 12, 27, 24, 4)
	mask.polygon([
		[CX + 9, CY - 2],
		[CX + 21, CY - 11],
		[CX + 21, CY + 11],
		[CX + 9, CY + 2],
	])
	// Steeper than the body's own diagonal, so the bar crosses the camera rather
	// than running along its edge.
	if (off) slash(mask, CX - 16, CY - 18, CX + 16, CY + 18)
	return mask
}

function drawHand() {
	const mask = new Mask()
	// Raised open hand: palm, four fingers, and a thumb up the left side.
	//
	// The fingers are staggered like a real hand (middle tallest, index and ring
	// shorter, little finger shortest) because equal-length stubs read as a comb.
	// The thumb rises *alongside* the palm rather than jutting away from it - an
	// angled stub off the palm's edge looks like a broken or backwards thumb.
	const fingers = [
		[CX - 8.5, CY - 19, 5], // index
		[CX - 2.6, CY - 23, 5.2], // middle - tallest
		[CX + 3.3, CY - 21, 5], // ring
		[CX + 8.6, CY - 15, 4.6], // little - shortest
	]
	for (const [x, top, w] of fingers) {
		// Extend into the palm so the joins are seamless once merged.
		mask.roundRect(x, top, w, CY + 8 - top, w / 2)
	}

	// Palm, drawn after the fingers so it covers their lower ends.
	mask.roundRect(CX - 10, CY - 9, 21, 22, 7)

	// Thumb: a short vertical capsule against the palm's left edge, angled very
	// slightly outward at the tip.
	mask.line(CX - 11.5, CY + 6, CX - 13, CY - 3, 6.4)
	return mask
}

function drawLeave() {
	const mask = new Mask()
	// Door frame, hollowed out.
	mask.roundRect(CX - 19, CY - 19, 20, 38, 3)
	mask.erase((x, y) => x > CX - 15 && x < CX - 4 && y > CY - 15 && y < CY + 15, [0, 0, SIZE, SIZE])
	// Arrow leaving through it.
	mask.line(CX - 6, CY, CX + 13, CY, 5)
	mask.polygon([
		[CX + 9, CY - 9],
		[CX + 20, CY],
		[CX + 9, CY + 9],
	])
	return mask
}

function drawSync() {
	const mask = new Mask()
	// Two arcs with arrowheads - the usual "refresh" mark.
	mask.arc(CX, CY, 15, 5, 200, 340)
	mask.arc(CX, CY, 15, 5, 20, 160)
	mask.polygon([
		[CX + 8, CY - 16],
		[CX + 20, CY - 12],
		[CX + 11, CY - 3],
	])
	mask.polygon([
		[CX - 8, CY + 16],
		[CX - 20, CY + 12],
		[CX - 11, CY + 3],
	])
	return mask
}

// ---------------------------------------------------------------------------
// Emoji reaction frames
// ---------------------------------------------------------------------------

const NOTO_BASE = 'https://cdn.jsdelivr.net/gh/googlefonts/noto-emoji@main/png/128/emoji_u'

/** Codepoints chosen to match the reaction ids the bridge understands. */
const REACTION_EMOJI = {
	like: '1f44d', // thumbs up
	love: '2764', // red heart
	applause: '1f44f', // clapping hands
	laugh: '1f602', // face with tears of joy
	surprised: '1f62e', // face with open mouth
}

async function loadEmoji(codepoint) {
	mkdirSync(EMOJI_CACHE, { recursive: true })
	const file = join(EMOJI_CACHE, `emoji_u${codepoint}.png`)
	if (!existsSync(file)) {
		const url = `${NOTO_BASE}${codepoint}.png`
		process.stdout.write(`  fetching ${url}\n`)
		const res = await fetch(url)
		if (!res.ok) throw new Error(`${url} -> HTTP ${res.status}`)
		writeFileSync(file, Buffer.from(await res.arrayBuffer()))
	}
	return decodePng(readFileSync(file))
}

/**
 * Per-reaction motion. `t` runs 0..1 over the loop, and every component is a
 * whole number of cycles so the loop closes seamlessly.
 *
 * Each motion pairs two components in *quadrature* (one sin, one cos of the
 * fundamental). That is deliberate rather than decorative: a single sinusoid -
 * or anything built on abs()/max() - is symmetric about its midpoint, so at 8
 * samples several frames come out byte-identical and the animation both wastes
 * payload and stutters. Quadrature traces a loop that never revisits the same
 * pose, which keeps all 8 frames distinct.
 */
const MOTION = {
	// Bounce, with the tilt lagging the rise so it reads as a nod.
	like: (t) => ({ sx: 1, sy: 1, rot: 8 * Math.cos(2 * Math.PI * t), dy: -6 * Math.sin(2 * Math.PI * t) }),
	// Two-beat pulse, like a heartbeat. The offset second harmonic supplies the
	// extra beat without re-introducing symmetry.
	love: (t) => {
		const s = 1 + 0.12 * Math.sin(2 * Math.PI * t) + 0.05 * Math.sin(4 * Math.PI * t + 1)
		return { sx: s, sy: s, rot: 0, dy: -2 * Math.cos(2 * Math.PI * t) }
	},
	// Horizontal squeeze reads as hands coming together.
	applause: (t) => ({
		sx: 1 - 0.15 * Math.sin(2 * Math.PI * t),
		sy: 1 + 0.05 * Math.sin(2 * Math.PI * t),
		rot: -8 * Math.cos(2 * Math.PI * t),
		dy: 0,
	}),
	// Rocking wobble.
	laugh: (t) => ({ sx: 1, sy: 1, rot: 12 * Math.sin(2 * Math.PI * t), dy: -3 * Math.cos(2 * Math.PI * t) }),
	// Pop in and out.
	surprised: (t) => {
		const s = 1 + 0.13 * Math.sin(2 * Math.PI * t)
		return { sx: s, sy: s, rot: 0, dy: -2 * Math.cos(2 * Math.PI * t) }
	},
}

/** Base on-screen size of the emoji, leaving headroom for the motion. */
const EMOJI_BOX = 50

/**
 * Renders one transformed frame. Works backwards from destination to source so
 * rotation and scale need no scatter/gap handling, supersampling each output
 * pixel and sampling the source bilinearly.
 */
function renderEmojiFrame(src, { sx, sy, rot, dy }) {
	const out = Buffer.alloc(SIZE * SIZE * 4)
	const rad = (rot * Math.PI) / 180
	const cos = Math.cos(rad)
	const sin = Math.sin(rad)
	// Destination pixels per source pixel.
	const scale = EMOJI_BOX / src.width
	const cyFrame = CY + dy
	const sub = 1 / (SS * 2)

	for (let y = 0; y < SIZE; y++) {
		for (let x = 0; x < SIZE; x++) {
			let r = 0
			let g = 0
			let b = 0
			let a = 0
			for (let oy = 0; oy < SS; oy++) {
				for (let ox = 0; ox < SS; ox++) {
					const px = x + (ox * 2 + 1) * sub
					const py = y + (oy * 2 + 1) * sub
					// Inverse transform: un-translate, un-rotate, un-scale.
					const tx = px - CX
					const ty = py - cyFrame
					const ux = (tx * cos + ty * sin) / (scale * sx)
					const uy = (-tx * sin + ty * cos) / (scale * sy)
					const fx = ux + src.width / 2
					const fy = uy + src.height / 2
					if (fx < 0 || fy < 0 || fx >= src.width - 1 || fy >= src.height - 1) continue

					const x0 = Math.floor(fx)
					const y0 = Math.floor(fy)
					const wx = fx - x0
					const wy = fy - y0
					for (let c = 0; c < 4; c++) {
						const i00 = (y0 * src.width + x0) * 4 + c
						const i10 = i00 + 4
						const i01 = i00 + src.width * 4
						const i11 = i01 + 4
						const top = src.data[i00] * (1 - wx) + src.data[i10] * wx
						const bottom = src.data[i01] * (1 - wx) + src.data[i11] * wx
						const v = top * (1 - wy) + bottom * wy
						if (c === 0) r += v
						else if (c === 1) g += v
						else if (c === 2) b += v
						else a += v
					}
				}
			}
			const n = SS * SS
			const i = (y * SIZE + x) * 4
			out[i] = Math.round(r / n)
			out[i + 1] = Math.round(g / n)
			out[i + 2] = Math.round(b / n)
			out[i + 3] = Math.round(a / n)
		}
	}
	return out
}

// ---------------------------------------------------------------------------
// Emit src/icons.ts
// ---------------------------------------------------------------------------

const b64 = (rgba) => encodePng(rgba, SIZE, SIZE).toString('base64')

async function main() {
	process.stdout.write('Drawing control glyphs...\n')
	const icons = {
		micOn: b64(drawMic(false).toRgba()),
		micOff: b64(drawMic(true).toRgba()),
		cameraOn: b64(drawCamera(false).toRgba()),
		cameraOff: b64(drawCamera(true).toRgba()),
		hand: b64(drawHand().toRgba()),
		leave: b64(drawLeave().toRgba()),
		sync: b64(drawSync().toRgba()),
	}

	process.stdout.write('Rendering reaction frames...\n')
	const frames = {}
	const still = {}
	const IDENTITY = { sx: 1, sy: 1, rot: 0, dy: 0 }
	for (const [id, codepoint] of Object.entries(REACTION_EMOJI)) {
		const src = await loadEmoji(codepoint)
		// Rendered separately because no frame of a quadrature loop is the neutral
		// pose - frame 0 is already mid-motion.
		still[id] = b64(renderEmojiFrame(src, IDENTITY))
		frames[id] = []
		for (let f = 0; f < FRAMES; f++) {
			frames[id].push(b64(renderEmojiFrame(src, MOTION[id](f / FRAMES))))
		}
		process.stdout.write(`  ${id}: ${FRAMES} frames + still\n`)
	}

	const lines = [
		'/*',
		' * GENERATED FILE - do not edit by hand.',
		' *',
		' * Produced by `npm run icons` (tools/generate-icons.mjs). Base64 PNGs are',
		' * embedded rather than loaded from disk because Companion resolves a module\'s',
		' * working directory differently between dev and packaged installs, and a',
		' * missing asset would fail silently as a blank button.',
		' *',
		' * Reaction artwork is derived from Noto Emoji, licensed under Apache-2.0:',
		' * https://github.com/googlefonts/noto-emoji',
		' */',
		'',
		`/** Milliseconds per reaction frame. Paired with REACTION_FRAMES; the animation timer uses this. */`,
		`export const FRAME_MS = 70`,
		'',
		'/** Flat white glyphs with alpha, so the feedback bgcolor shows through. */',
		'export const ICONS = {',
		...Object.entries(icons).map(([k, v]) => `\t${k}: '${v}',`),
		'} as const',
		'',
		'/** Neutral, untransformed artwork - shown when a reaction button is not animating. */',
		'export const REACTION_STILL: Record<string, string> = {',
		...Object.entries(still).map(([k, v]) => `\t${k}: '${v}',`),
		'}',
		'',
		'/** One animation loop per reaction id, in order. */',
		'export const REACTION_FRAMES: Record<string, string[]> = {',
		...Object.entries(frames).map(([k, v]) => `\t${k}: [\n${v.map((f) => `\t\t'${f}',`).join('\n')}\n\t],`),
		'}',
		'',
	]

	writeFileSync(OUT_FILE, lines.join('\n'))
	const kb = Math.round(readFileSync(OUT_FILE).length / 1024)
	process.stdout.write(`Wrote ${OUT_FILE} (${kb} KB)\n`)
}

await main()
