import {
	combineRgb,
	type CompanionAdvancedFeedbackResult,
	type CompanionFeedbackDefinitions,
} from '@companion-module/base'
import { ICONS, REACTION_FRAMES, REACTION_STILL } from './icons.js'
import { REACTIONS } from './actions.js'
import type { TeamsDeckInstance } from './main.js'

/** Feedback ids, so presets and checkFeedbacks calls cannot drift from the definitions. */
export const FEEDBACK_IDS = [
	'isMuted',
	'isCameraOff',
	'isHandRaised',
	'isInMeeting',
	'bridgeConnected',
	'reactionIcon',
] as const

const WHITE = combineRgb(255, 255, 255)
const RED = combineRgb(255, 0, 0)
const AMBER = combineRgb(255, 153, 0)
const GREEN = combineRgb(0, 153, 51)
const DARK = combineRgb(0, 0, 0)

export function getFeedbackDefinitions(instance: TeamsDeckInstance): CompanionFeedbackDefinitions {
	return {
		// Muted and camera-off carry a slashed icon as well as the red background,
		// so the button still reads correctly for colour-blind users and in photos.
		// The preset's base style supplies the green "live" icon; this overrides it.
		isMuted: {
			type: 'boolean',
			name: 'Microphone is muted',
			description: 'Reflects the bridge\'s tracked mute state, not what Teams actually reports.',
			defaultStyle: { bgcolor: RED, color: WHITE, png64: ICONS.micOff },
			options: [],
			callback: () => instance.state.muted,
		},
		isCameraOff: {
			type: 'boolean',
			name: 'Camera is off',
			defaultStyle: { bgcolor: RED, color: WHITE, png64: ICONS.cameraOff },
			options: [],
			callback: () => instance.state.cameraOff,
		},
		isHandRaised: {
			type: 'boolean',
			name: 'Hand is raised',
			defaultStyle: { bgcolor: AMBER, color: DARK, png64: ICONS.hand },
			options: [],
			callback: () => instance.state.handRaised,
		},
		isInMeeting: {
			type: 'boolean',
			name: 'In a meeting',
			defaultStyle: { bgcolor: GREEN, color: WHITE },
			options: [],
			callback: () => instance.state.inMeeting,
		},
		bridgeConnected: {
			type: 'boolean',
			name: 'Bridge is connected',
			description: 'True when the handshake with the TeamsDeck Bridge has succeeded.',
			defaultStyle: { bgcolor: GREEN, color: WHITE, png64: ICONS.sync },
			options: [],
			callback: () => instance.isBridgeConnected,
		},

		// Animated, so it has to be an 'advanced' feedback: a boolean feedback's
		// defaultStyle is fixed at definition time, whereas this callback is free to
		// return a different frame each time it runs. The frame comes from the
		// instance, which runs a short one-shot timer when the button is pressed.
		reactionIcon: {
			type: 'advanced',
			name: 'Reaction icon',
			description:
				'Shows the emoji for a reaction, and plays a short animation when the button is pressed.',
			options: [
				{
					type: 'dropdown',
					id: 'reaction',
					label: 'Reaction',
					default: REACTIONS[0].id,
					choices: REACTIONS.map((r) => ({ id: r.id, label: r.label })),
				},
			],
			callback: (feedback): CompanionAdvancedFeedbackResult => {
				const id = String(feedback.options.reaction)
				const frames = REACTION_FRAMES[id]
				if (!frames?.length) return {}
				const frame = instance.frameFor(id)
				// At rest, use the dedicated neutral render - no frame of the loop is
				// the untransformed pose, so frame 0 would look caught mid-motion.
				if (frame === null) return { png64: REACTION_STILL[id] ?? frames[0] }
				return { png64: frames[frame % frames.length] }
			},
		},
	}
}
