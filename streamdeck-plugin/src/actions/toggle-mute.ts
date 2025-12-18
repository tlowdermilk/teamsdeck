import streamDeck, {
  action,
  KeyDownEvent,
  SingletonAction,
  WillAppearEvent,
  WillDisappearEvent,
} from "@elgato/streamdeck";
import { getBridgeClient, TeamsState } from "../services/bridge-client";

/**
 * Toggle Mute action for Microsoft Teams.
 */
@action({ UUID: "com.milkplanet.teamsdeck.toggle-mute" })
export class ToggleMuteAction extends SingletonAction {
  private stateHandler: ((state: TeamsState) => void) | null = null;

  override onWillAppear(ev: WillAppearEvent<object>): void {
    const client = getBridgeClient();
    streamDeck.logger.info("[ToggleMute] Action appeared");

    // Update state when it changes
    this.stateHandler = (state: TeamsState) => {
      streamDeck.logger.debug(`[ToggleMute] State update - muted: ${state.muted}, teamsRunning: ${state.teamsRunning}`);
      ev.action.setState(state.muted ? 1 : 0);
    };

    client.onStateChange(this.stateHandler);

    // Set initial state only if connected, otherwise wait for first state update
    if (client.isConnected) {
      const currentState = client.currentState;
      streamDeck.logger.info(`[ToggleMute] Initial state - connected: ${client.isConnected}, teamsRunning: ${currentState.teamsRunning}, muted: ${currentState.muted}`);
      ev.action.setState(currentState.muted ? 1 : 0);
      
      // Request fresh state from bridge
      client.requestSync();
    } else {
      streamDeck.logger.info("[ToggleMute] Not yet connected, waiting for first state update");
      // State will be set when first state message arrives via stateHandler
    }
  }

  override onWillDisappear(_ev: WillDisappearEvent<object>): void {
    if (this.stateHandler) {
      getBridgeClient().offStateChange(this.stateHandler);
      this.stateHandler = null;
    }
  }

  override onKeyDown(ev: KeyDownEvent<object>): void {
    const client = getBridgeClient();
    const state = client.currentState;
    
    streamDeck.logger.info(`[ToggleMute] Key pressed - connected: ${client.isConnected}, teamsRunning: ${state.teamsRunning}, inMeeting: ${state.inMeeting}`);

    if (!client.isConnected) {
      streamDeck.logger.warn("[ToggleMute] Not connected to bridge - showing alert");
      ev.action.showAlert();
      return;
    }

    if (!state.teamsRunning) {
      streamDeck.logger.warn("[ToggleMute] Teams not running - showing alert");
      ev.action.showAlert();
      return;
    }

    streamDeck.logger.info("[ToggleMute] Sending toggleMute command to bridge");
    client.sendCommand("toggleMute");
  }
}
