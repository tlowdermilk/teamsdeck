import { InstanceBase, InstanceStatus, runEntrypoint, type SomeCompanionConfigField } from '@companion-module/base'
import { BridgeClient, type TeamsState } from './bridge-client.js'
import { getConfigFields, type TeamsDeckConfig } from './config.js'
import { getActionDefinitions } from './actions.js'
import { FEEDBACK_IDS, getFeedbackDefinitions } from './feedbacks.js'
import { getPresetDefinitions } from './presets.js'
import { getVariableDefinitions, getVariableValues } from './variables.js'
import { UpgradeScripts } from './upgrades.js'
import { FRAME_MS } from './icons.js'

/**
 * Companion connection for the TeamsDeck Bridge.
 *
 * All Teams control lives in the bridge; this module is a thin client on the
 * same localhost WebSocket protocol the Stream Deck plugin uses.
 */
export class TeamsDeckInstance extends InstanceBase<TeamsDeckConfig> {
	private client: BridgeClient | null = null
	private config: TeamsDeckConfig = { host: '127.0.0.1', port: 5123, token: '' }

	private teamsState: TeamsState = {
		muted: false,
		cameraOff: false,
		handRaised: false,
		teamsRunning: false,
		inMeeting: false,
	}

	/** Latest state broadcast by the bridge. Read by the feedback callbacks. */
	get state(): TeamsState {
		return this.teamsState
	}

	get isBridgeConnected(): boolean {
		return this.client?.isReady ?? false
	}

	/**
	 * Reaction animations are one-shot: pressing a reaction button plays a single
	 * loop on that reaction's buttons, then they settle back to the still icon.
	 * Keyed by reaction id so pressing Love does not animate the Like button.
	 */
	private playing = new Map<string, { frame: number; timer: NodeJS.Timeout }>()

	/** Frame index for a reaction, or null when it is not currently playing. */
	frameFor(reactionId: string): number | null {
		return this.playing.get(reactionId)?.frame ?? null
	}

	/**
	 * Plays one animation loop for a reaction. Pressing again while it runs
	 * restarts it rather than stacking a second timer.
	 */
	playReaction(reactionId: string, frameCount: number): void {
		this.stopReaction(reactionId)
		if (frameCount <= 0) return

		const timer = setInterval(() => {
			const entry = this.playing.get(reactionId)
			if (!entry) return
			entry.frame++
			if (entry.frame >= frameCount) {
				// Loop finished - drop back to the still icon.
				this.stopReaction(reactionId)
			}
			this.checkFeedbacks('reactionIcon')
		}, FRAME_MS)

		this.playing.set(reactionId, { frame: 0, timer })
		this.checkFeedbacks('reactionIcon')
	}

	private stopReaction(reactionId: string): void {
		const entry = this.playing.get(reactionId)
		if (!entry) return
		clearInterval(entry.timer)
		this.playing.delete(reactionId)
	}

	/** Stops every in-flight animation. Used by destroy() and on disconnect. */
	private stopAllReactions(): void {
		for (const id of [...this.playing.keys()]) this.stopReaction(id)
	}

	async init(config: TeamsDeckConfig): Promise<void> {
		this.config = config

		this.setActionDefinitions(getActionDefinitions(this))
		this.setFeedbackDefinitions(getFeedbackDefinitions(this))
		this.setPresetDefinitions(getPresetDefinitions())
		this.setVariableDefinitions(getVariableDefinitions())
		this.publishState()

		this.openConnection()
	}

	async configUpdated(config: TeamsDeckConfig): Promise<void> {
		this.config = config
		this.closeConnection()
		this.openConnection()
	}

	async destroy(): Promise<void> {
		// Both the socket and any in-flight frame timers have to go, or a deleted
		// connection leaves live intervals redrawing buttons.
		this.stopAllReactions()
		this.closeConnection()
	}

	getConfigFields(): SomeCompanionConfigField[] {
		return getConfigFields()
	}

	/**
	 * Sends a command, or warns if the bridge is not reachable.
	 * Returns whether it was actually sent, so callers can avoid reacting to a
	 * press that did nothing.
	 */
	sendCommand(action: string, reaction?: string): boolean {
		if (!this.client?.isConnected) {
			this.log('warn', `Cannot send ${action}: not connected to the TeamsDeck Bridge`)
			return false
		}
		this.client.sendCommand(action, reaction)
		return true
	}

	requestSync(): void {
		this.client?.requestSync()
	}

	private openConnection(): void {
		const host = this.config.host?.trim() || '127.0.0.1'
		const port = Number(this.config.port) || 5123

		this.client = new BridgeClient(
			{ host, port, token: this.config.token?.trim() ?? '', name: this.label },
			{
				log: (level, message) => this.log(level, message),
				onConnecting: (url) => {
					this.updateStatus(InstanceStatus.Connecting)
					this.log('debug', `Connecting to bridge at ${url}`)
				},
				onReady: (version) => {
					this.updateStatus(InstanceStatus.Ok)
					this.log('info', `Connected to TeamsDeck Bridge ${version}`)
					this.publishState()
				},
				onAuthFailed: (error) => {
					this.updateStatus(InstanceStatus.AuthenticationFailure, error)
					this.log('error', `Bridge rejected the handshake: ${error}. Check the Client Token in this connection's config.`)
					this.publishState()
				},
				onDisconnected: (reason) => {
					this.updateStatus(InstanceStatus.ConnectionFailure, 'Bridge not reachable')
					this.log('debug', `Disconnected from bridge: ${reason}`)
					// Teams state is unknown once the bridge is gone, so stop
					// claiming the last values are current.
					this.teamsState = {
						muted: false,
						cameraOff: false,
						handRaised: false,
						teamsRunning: false,
						inMeeting: false,
					}
					this.publishState()
				},
				onStateChange: (state) => {
					this.teamsState = state
					this.publishState()
				},
			},
		)

		this.client.connect()
	}

	private closeConnection(): void {
		this.client?.disconnect()
		this.client = null
	}

	/** Pushes the current state to both feedbacks and variables. */
	private publishState(): void {
		this.setVariableValues(getVariableValues(this.teamsState, this.isBridgeConnected))
		this.checkFeedbacks(...FEEDBACK_IDS)
	}
}

runEntrypoint(TeamsDeckInstance, UpgradeScripts)
