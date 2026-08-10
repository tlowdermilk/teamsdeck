import { combineRgb, type CompanionPresetDefinitions } from '@companion-module/base'
import { REACTIONS } from './actions.js'
import { ICONS } from './icons.js'

const WHITE = combineRgb(255, 255, 255)
const DARK = combineRgb(0, 0, 0)
const RED = combineRgb(255, 0, 0)
const AMBER = combineRgb(255, 153, 0)
const GREEN = combineRgb(0, 153, 51)

const CATEGORY = 'Teams'

/**
 * Shared look for the labelled control buttons: small caption pinned to the
 * bottom, in the clear space the glyphs are drawn to leave. No pngalignment -
 * the images are full 72x72 with the glyph position already baked in.
 */
const LABEL = { size: '7', color: WHITE, alignment: 'center:bottom' } as const

/**
 * Drag-and-drop buttons for Companion's Presets tab. Each one arrives already
 * bound to the matching feedback, so a dropped button shows state immediately.
 *
 * Mute and Camera use green-is-good/red-is-off: the base style below is the
 * green "live" look, and the isMuted / isCameraOff feedbacks override it with
 * red plus a slashed icon. Written this way round because a feedback can only
 * add a style when true - the safe state has to live in the base style.
 *
 * The glyphs are drawn with clear space along the bottom, so a short label sits
 * under the icon without crowding it. Reactions are left unlabelled - the emoji
 * needs no caption, and the button name still shows in the topbar.
 */
export function getPresetDefinitions(): CompanionPresetDefinitions {
	const presets: CompanionPresetDefinitions = {
		toggleMute: {
			type: 'button',
			category: CATEGORY,
			name: 'Toggle Mute',
			style: { ...LABEL, text: 'Mute', bgcolor: GREEN, png64: ICONS.micOn },
			steps: [{ down: [{ actionId: 'toggleMute', options: {} }], up: [] }],
			feedbacks: [
				{ feedbackId: 'isMuted', options: {}, style: { bgcolor: RED, color: WHITE, png64: ICONS.micOff } },
			],
		},
		toggleCamera: {
			type: 'button',
			category: CATEGORY,
			name: 'Toggle Camera',
			style: { ...LABEL, text: 'Cam', bgcolor: GREEN, png64: ICONS.cameraOn },
			steps: [{ down: [{ actionId: 'toggleCamera', options: {} }], up: [] }],
			feedbacks: [
				{ feedbackId: 'isCameraOff', options: {}, style: { bgcolor: RED, color: WHITE, png64: ICONS.cameraOff } },
			],
		},
		toggleHand: {
			type: 'button',
			category: CATEGORY,
			name: 'Toggle Raised Hand',
			style: { ...LABEL, text: 'Hand', bgcolor: DARK, png64: ICONS.hand },
			steps: [{ down: [{ actionId: 'toggleHand', options: {} }], up: [] }],
			// Dark text on amber - white would be unreadable.
			feedbacks: [{ feedbackId: 'isHandRaised', options: {}, style: { bgcolor: AMBER, color: DARK } }],
		},
		leaveMeeting: {
			type: 'button',
			category: CATEGORY,
			name: 'Leave Meeting',
			style: { ...LABEL, text: 'Leave', bgcolor: DARK, png64: ICONS.leave },
			steps: [{ down: [{ actionId: 'leaveMeeting', options: {} }], up: [] }],
			// Lights up while a meeting is running, so the button reads as "armed".
			feedbacks: [{ feedbackId: 'isInMeeting', options: {}, style: { bgcolor: RED, color: WHITE } }],
		},
		sync: {
			type: 'button',
			category: CATEGORY,
			name: 'Sync State',
			style: { ...LABEL, text: 'Sync', bgcolor: DARK, png64: ICONS.sync },
			steps: [{ down: [{ actionId: 'sync', options: {} }], up: [] }],
			feedbacks: [{ feedbackId: 'bridgeConnected', options: {}, style: { bgcolor: GREEN, color: WHITE } }],
		},
	}

	// One preset per reaction so each is a single drag. The icon comes from the
	// animated reactionIcon feedback rather than the base style - an advanced
	// feedback is the only thing that can vary the image per frame.
	for (const reaction of REACTIONS) {
		presets[`reaction_${reaction.id}`] = {
			type: 'button',
			category: CATEGORY,
			name: `Reaction: ${reaction.label}`,
			style: { text: '', size: '14', color: WHITE, bgcolor: DARK },
			steps: [{ down: [{ actionId: 'reaction', options: { reaction: reaction.id } }], up: [] }],
			feedbacks: [{ feedbackId: 'reactionIcon', options: { reaction: reaction.id } }],
		}
	}

	return presets
}
