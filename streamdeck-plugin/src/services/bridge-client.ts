export interface TeamsState {
  muted: boolean;
  cameraOff: boolean;
  handRaised: boolean;
  teamsRunning: boolean;
  inMeeting: boolean;
}

export interface CommandMessage {
  type: "command";
  action: string;
  reaction?: string;
}

export interface SyncMessage {
  type: "sync";
}

export type OutgoingMessage = CommandMessage | SyncMessage;

export interface StateMessage {
  type: "state";
  muted: boolean;
  cameraOff: boolean;
  handRaised: boolean;
  teamsRunning: boolean;
  inMeeting: boolean;
}

type StateListener = (state: TeamsState) => void;
type ConnectionListener = () => void;
type ErrorListener = (error: Error) => void;

/**
 * WebSocket client for communicating with the TeamsDeck Bridge application.
 */
export class BridgeClient {
  private ws: WebSocket | null = null;
  private url: string;
  private reconnectAttempts = 0;
  private maxReconnectAttempts = 10;
  private reconnectDelay = 1000;
  private maxReconnectDelay = 30000;
  private reconnectTimer: ReturnType<typeof setTimeout> | null = null;
  private isConnecting = false;
  private shouldReconnect = true;

  private stateListeners: StateListener[] = [];
  private connectedListeners: ConnectionListener[] = [];
  private disconnectedListeners: ConnectionListener[] = [];
  private errorListeners: ErrorListener[] = [];

  private _currentState: TeamsState = {
    muted: false,
    cameraOff: false,
    handRaised: false,
    teamsRunning: false,
    inMeeting: false,
  };

  constructor(port: number = 5123) {
    this.url = `ws://127.0.0.1:${port}`;
  }

  /**
   * Gets the current Teams state.
   */
  get currentState(): TeamsState {
    return { ...this._currentState };
  }

  /**
   * Gets whether the client is connected.
   */
  get isConnected(): boolean {
    return this.ws?.readyState === WebSocket.OPEN;
  }

  /**
   * Adds a state change listener.
   */
  onStateChange(listener: StateListener): void {
    this.stateListeners.push(listener);
  }

  /**
   * Adds a connected listener.
   */
  onConnected(listener: ConnectionListener): void {
    this.connectedListeners.push(listener);
  }

  /**
   * Adds a disconnected listener.
   */
  onDisconnected(listener: ConnectionListener): void {
    this.disconnectedListeners.push(listener);
  }

  /**
   * Adds an error listener.
   */
  onError(listener: ErrorListener): void {
    this.errorListeners.push(listener);
  }

  /**
   * Removes a state change listener.
   */
  offStateChange(listener: StateListener): void {
    const index = this.stateListeners.indexOf(listener);
    if (index > -1) {
      this.stateListeners.splice(index, 1);
    }
  }

  /**
   * Connects to the bridge application.
   */
  connect(): void {
    if (this.isConnecting || this.isConnected) {
      return;
    }

    this.shouldReconnect = true;
    this.isConnecting = true;

    try {
      this.ws = new WebSocket(this.url);

      this.ws.onopen = () => {
        this.isConnecting = false;
        this.reconnectAttempts = 0;
        this.reconnectDelay = 1000;
        console.log("Connected to TeamsDeck Bridge");
        this.connectedListeners.forEach((l) => l());

        // Request initial state sync
        this.requestSync();
      };

      this.ws.onclose = () => {
        this.isConnecting = false;
        console.log("Disconnected from TeamsDeck Bridge");
        this.disconnectedListeners.forEach((l) => l());

        if (this.shouldReconnect) {
          this.scheduleReconnect();
        }
      };

      this.ws.onerror = () => {
        this.isConnecting = false;
        console.error("WebSocket error");
        this.errorListeners.forEach((l) =>
          l(new Error("WebSocket connection error"))
        );
      };

      this.ws.onmessage = (event) => {
        this.handleMessage(event.data as string);
      };
    } catch (error) {
      this.isConnecting = false;
      console.error("Failed to create WebSocket:", error);
      this.scheduleReconnect();
    }
  }

  /**
   * Disconnects from the bridge application.
   */
  disconnect(): void {
    this.shouldReconnect = false;

    if (this.reconnectTimer) {
      clearTimeout(this.reconnectTimer);
      this.reconnectTimer = null;
    }

    if (this.ws) {
      this.ws.close();
      this.ws = null;
    }
  }

  /**
   * Sends a command to the bridge.
   */
  sendCommand(action: string, reaction?: string): void {
    const message: CommandMessage = {
      type: "command",
      action,
    };

    if (reaction) {
      message.reaction = reaction;
    }

    this.send(message);
  }

  /**
   * Requests a state sync from the bridge.
   */
  requestSync(): void {
    const message: SyncMessage = { type: "sync" };
    this.send(message);
  }

  private send(message: OutgoingMessage): void {
    if (!this.isConnected) {
      console.warn("Cannot send message: not connected");
      return;
    }

    try {
      this.ws!.send(JSON.stringify(message));
    } catch (error) {
      console.error("Failed to send message:", error);
    }
  }

  private handleMessage(data: string): void {
    try {
      const message = JSON.parse(data);

      if (message.type === "state") {
        const stateMessage = message as StateMessage;
        this._currentState = {
          muted: stateMessage.muted,
          cameraOff: stateMessage.cameraOff,
          handRaised: stateMessage.handRaised,
          teamsRunning: stateMessage.teamsRunning,
          inMeeting: stateMessage.inMeeting,
        };

        this.stateListeners.forEach((l) => l(this._currentState));
      }
    } catch (error) {
      console.error("Failed to parse message:", error);
    }
  }

  private scheduleReconnect(): void {
    if (!this.shouldReconnect) {
      return;
    }

    if (this.reconnectAttempts >= this.maxReconnectAttempts) {
      console.error("Max reconnect attempts reached");
      return;
    }

    this.reconnectAttempts++;
    const delay = Math.min(
      this.reconnectDelay * Math.pow(2, this.reconnectAttempts - 1),
      this.maxReconnectDelay
    );

    console.log(
      `Reconnecting in ${delay}ms (attempt ${this.reconnectAttempts}/${this.maxReconnectAttempts})`
    );

    this.reconnectTimer = setTimeout(() => {
      this.reconnectTimer = null;
      this.connect();
    }, delay);
  }
}

// Singleton instance
let bridgeClientInstance: BridgeClient | null = null;

/**
 * Gets the singleton bridge client instance.
 */
export function getBridgeClient(): BridgeClient {
  if (!bridgeClientInstance) {
    bridgeClientInstance = new BridgeClient();
  }
  return bridgeClientInstance;
}
