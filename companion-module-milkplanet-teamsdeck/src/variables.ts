import type { CompanionVariableDefinition, CompanionVariableValues } from '@companion-module/base'
import type { TeamsState } from './bridge-client.js'

export function getVariableDefinitions(): CompanionVariableDefinition[] {
	return [
		{ variableId: 'muted', name: 'Microphone muted' },
		{ variableId: 'cameraOff', name: 'Camera off' },
		{ variableId: 'handRaised', name: 'Hand raised' },
		{ variableId: 'inMeeting', name: 'In a meeting' },
		{ variableId: 'teamsRunning', name: 'Teams running' },
		{ variableId: 'bridgeConnected', name: 'Bridge connected' },
	]
}

export function getVariableValues(state: TeamsState, bridgeConnected: boolean): CompanionVariableValues {
	return {
		muted: state.muted,
		cameraOff: state.cameraOff,
		handRaised: state.handRaised,
		inMeeting: state.inMeeting,
		teamsRunning: state.teamsRunning,
		bridgeConnected: bridgeConnected,
	}
}
