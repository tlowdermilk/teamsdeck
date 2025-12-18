import {
  action,
  KeyDownEvent,
  SingletonAction,
  WillAppearEvent,
  WillDisappearEvent,
} from "@elgato/streamdeck";
import { getBridgeClient, TeamsState } from "../services/bridge-client";

/**
 * Toggle Camera action for Microsoft Teams.
 */
@action({ UUID: "com.milkplanet.teamsdeck.toggle-camera" })
export class ToggleCameraAction extends SingletonAction {
  private stateHandler: ((state: TeamsState) => void) | null = null;

  override onWillAppear(ev: WillAppearEvent<object>): void {
    const client = getBridgeClient();

    // Update state when it changes
    this.stateHandler = (state: TeamsState) => {
      ev.action.setState(state.cameraOff ? 1 : 0);
    };

    client.onStateChange(this.stateHandler);

    // Set initial state only if connected, otherwise wait for first state update
    if (client.isConnected) {
      const currentState = client.currentState;
      ev.action.setState(currentState.cameraOff ? 1 : 0);
      
      // Request fresh state from bridge
      client.requestSync();
    }
    // State will be set when first state message arrives via stateHandler
  }

  override onWillDisappear(_ev: WillDisappearEvent<object>): void {
    if (this.stateHandler) {
      getBridgeClient().offStateChange(this.stateHandler);
      this.stateHandler = null;
    }
  }

  override onKeyDown(ev: KeyDownEvent<object>): void {
    const client = getBridgeClient();

    if (!client.isConnected) {
      ev.action.showAlert();
      return;
    }

    if (!client.currentState.teamsRunning) {
      ev.action.showAlert();
      return;
    }

    client.sendCommand("toggleCamera");
  }
}
