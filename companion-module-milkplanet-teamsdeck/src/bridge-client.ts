import WebSocket from 'ws'
import type { LogLevel } from '@companion-module/base'

/** Mirrors StateMessage in src/TeamsDeckBridge/Models/WebSocketMessages.cs. */
export interface TeamsState {
	muted: boolean
	cameraOff: boolean
	handRaised: boolean
	teamsRunning: boolean
	inMeeting: boolean
}

export interface CommandMessage {
	type: 'command'
	action: string
	reaction?: string
}

export interface SyncMessage {
	type: 'sync'
}

export interface HelloMessage {
	type: 'hello'
	client: 'companion'
	name?: string
	token?: string
}

export type OutgoingMessage = CommandMessage | SyncMessage | HelloMessage

export interface BridgeClientOptions {
	host: string
	port: number
	token: string
	/** Name the bridge shows in its log, e.g. the Companion instance label. */
	name: string
}

export interface BridgeClientCallbacks {
	log: (level: LogLevel, message: string) => void
	/** Handshake accepted - the bridge is ready for commands. */
	onReady: (bridgeVersion: string) => void
	/** Handshake rejected because the token did not match. */
	onAuthFailed: (error: string) => void
	onStateChange: (state: TeamsState) => void
	onConnecting: (url: string) => void
	onDisconnected: (reason: string) => void
}

const INITIAL_RECONNECT_DELAY = 1000
const MAX_RECONNECT_DELAY = 30000

/**
 * WebSocket client for the TeamsDeck Bridge.
 *
 * Ported from streamdeck-plugin/src/services/bridge-client.ts, with three
 * differences: it performs the "hello" handshake, it retries forever (a
 * Companion connection is long-lived, unlike a Stream Deck plugin session),
 * and it reports through Companion callbacks instead of the console.
 */
export class BridgeClient {
	private ws: WebSocket | null = null
	private readonly url: string
	private reconnectAttempts = 0
	private reconnectTimer: NodeJS.Timeout | null = null
	private isConnecting = false
	private shouldReconnect = true
	private handshakeComplete = false

	private state: TeamsState = {
		muted: false,
		cameraOff: false,
		handRaised: false,
		teamsRunning: false,
		inMeeting: false,
	}

	constructor(
		private readonly options: BridgeClientOptions,
		private readonly callbacks: BridgeClientCallbacks,
	) {
		this.url = `ws://${options.host}:${options.port}`
	}

	get currentState(): TeamsState {
		return { ...this.state }
	}

	/** True once the socket is open and the bridge accepted our handshake. */
	get isReady(): boolean {
		return this.ws?.readyState === WebSocket.OPEN && this.handshakeComplete
	}

	get isConnected(): boolean {
		return this.ws?.readyState === WebSocket.OPEN
	}

	connect(): void {
		if (this.isConnecting || this.isConnected) return

		this.shouldReconnect = true
		this.isConnecting = true
		this.handshakeComplete = false
		this.callbacks.onConnecting(this.url)

		try {
			this.ws = new WebSocket(this.url)

			this.ws.on('open', () => {
				this.isConnecting = false
				this.reconnectAttempts = 0
				this.callbacks.log('debug', `Connected to ${this.url}, identifying`)

				// Identify before anything else so the bridge can label this client
				// and, when it requires a token, authorise the sync that follows.
				this.sendRaw({
					type: 'hello',
					client: 'companion',
					name: this.options.name,
					token: this.options.token || undefined,
				})
				this.requestSync()
			})

			this.ws.on('close', (code: number, reason: Buffer) => {
				this.isConnecting = false
				this.handshakeComplete = false
				const detail = reason?.toString() || 'none'
				this.callbacks.onDisconnected(`code ${code} (${detail})`)
				if (this.shouldReconnect) this.scheduleReconnect()
			})

			this.ws.on('error', (error: Error) => {
				this.isConnecting = false
				// Fires alongside 'close', which handles the reconnect.
				this.callbacks.log('debug', `WebSocket error: ${error.message}`)
			})

			this.ws.on('message', (data: WebSocket.RawData) => {
				this.handleMessage(data.toString())
			})
		} catch (error) {
			this.isConnecting = false
			this.callbacks.log('error', `Failed to create WebSocket: ${String(error)}`)
			this.scheduleReconnect()
		}
	}

	/** Closes the socket and stops reconnecting. Must be called from destroy(). */
	disconnect(): void {
		this.shouldReconnect = false
		this.handshakeComplete = false

		if (this.reconnectTimer) {
			clearTimeout(this.reconnectTimer)
			this.reconnectTimer = null
		}

		if (this.ws) {
			this.ws.removeAllListeners()
			try {
				this.ws.close()
			} catch {
				// Already closing
			}
			this.ws = null
		}
	}

	sendCommand(action: string, reaction?: string): void {
		const message: CommandMessage = { type: 'command', action }
		if (reaction) message.reaction = reaction
		this.sendRaw(message)
	}

	requestSync(): void {
		this.sendRaw({ type: 'sync' })
	}

	private sendRaw(message: OutgoingMessage): void {
		if (!this.isConnected) {
			this.callbacks.log('warn', `Cannot send ${message.type}: not connected to the bridge`)
			return
		}

		try {
			this.ws!.send(JSON.stringify(message))
		} catch (error) {
			this.callbacks.log('error', `Failed to send ${message.type}: ${String(error)}`)
		}
	}

	private handleMessage(data: string): void {
		let message: Record<string, unknown>
		try {
			message = JSON.parse(data)
		} catch (error) {
			this.callbacks.log('warn', `Failed to parse message from bridge: ${String(error)}`)
			return
		}

		switch (message.type) {
			case 'state':
				this.state = {
					muted: Boolean(message.muted),
					cameraOff: Boolean(message.cameraOff),
					handRaised: Boolean(message.handRaised),
					teamsRunning: Boolean(message.teamsRunning),
					inMeeting: Boolean(message.inMeeting),
				}
				this.callbacks.onStateChange(this.currentState)
				break

			case 'helloResult':
				if (message.ok) {
					this.handshakeComplete = true
					this.callbacks.onReady(String(message.version ?? 'unknown'))
				} else {
					// The bridge closes the socket right after this, so stop
					// retrying - a wrong token will not fix itself.
					this.shouldReconnect = false
					this.callbacks.onAuthFailed(String(message.error ?? 'Handshake rejected'))
				}
				break

			default:
				this.callbacks.log('debug', `Ignoring unknown message type: ${String(message.type)}`)
				break
		}
	}

	private scheduleReconnect(): void {
		if (!this.shouldReconnect || this.reconnectTimer) return

		this.reconnectAttempts++
		const delay = Math.min(
			INITIAL_RECONNECT_DELAY * Math.pow(2, this.reconnectAttempts - 1),
			MAX_RECONNECT_DELAY,
		)

		this.callbacks.log('debug', `Reconnecting in ${delay}ms (attempt ${this.reconnectAttempts})`)

		this.reconnectTimer = setTimeout(() => {
			this.reconnectTimer = null
			this.connect()
		}, delay)
	}
}
