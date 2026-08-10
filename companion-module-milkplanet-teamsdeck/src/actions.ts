import type { CompanionActionDefinitions } from '@companion-module/base'
import { REACTION_FRAMES } from './icons.js'
import type { TeamsDeckInstance } from './main.js'

/**
 * Reaction keys the bridge understands.
 * Must match the dictionary in src/TeamsDeckBridge/Services/UIAutomationService.cs.
 */
export const REACTIONS = [
	{ id: 'like', label: 'Like' },
	{ id: 'love', label: 'Love' },
	{ id: 'applause', label: 'Applause' },
	{ id: 'laugh', label: 'Laugh' },
	{ id: 'surprised', label: 'Surprised' },
] as const

export function getActionDefinitions(instance: TeamsDeckInstance): CompanionActionDefinitions {
	return {
		// The bridge lowercases the action before matching, but these camelCase
		// strings are the protocol convention the Stream Deck plugin also uses.
		// Braces matter: sendCommand returns a boolean, and an action callback must
		// resolve to void.
		toggleMute: {
			name: 'Toggle Mute',
			options: [],
			callback: () => {
				instance.sendCommand('toggleMute')
			},
		},
		toggleCamera: {
			name: 'Toggle Camera',
			options: [],
			callback: () => {
				instance.sendCommand('toggleCamera')
			},
		},
		toggleHand: {
			name: 'Toggle Raised Hand',
			options: [],
			callback: () => {
				instance.sendCommand('toggleHand')
			},
		},
		leaveMeeting: {
			name: 'Leave Meeting',
			options: [],
			callback: () => {
				instance.sendCommand('leaveMeeting')
			},
		},
		reaction: {
			name: 'Send Reaction',
			description: 'Reactions go through UI Automation and may fail on some Teams versions or languages.',
			options: [
				{
					type: 'dropdown',
					id: 'reaction',
					label: 'Reaction',
					default: REACTIONS[0].id,
					choices: REACTIONS.map((r) => ({ id: r.id, label: r.label })),
				},
			],
			callback: (event) => {
				const reaction = String(event.options.reaction)
				// Animate only if the command actually went out, so a button press
				// against a dead bridge doesn't imply something happened.
				if (instance.sendCommand('reaction', reaction)) {
					// Read the length from the artwork so regenerating with a different
					// frame count cannot desync the two.
					instance.playReaction(reaction, REACTION_FRAMES[reaction]?.length ?? 0)
				}
			},
		},
		sync: {
			name: 'Sync State',
			description:
				'Asks the bridge to re-broadcast its state. The bridge tracks state optimistically, so this resets toggles to their defaults rather than reading Teams.',
			options: [],
			callback: () => instance.requestSync(),
		},
	}
}
