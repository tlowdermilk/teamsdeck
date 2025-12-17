import {
  action,
  KeyDownEvent,
  SingletonAction,
  WillAppearEvent,
  WillDisappearEvent,
} from "@elgato/streamdeck";
import { getBridgeClient, TeamsState } from "../services/bridge-client";

/**
 * Toggle Raise Hand action for Microsoft Teams.
 */
@action({ UUID: "com.milkplanet.teamsdeck.toggle-hand" })
export class ToggleHandAction extends SingletonAction {
  private stateHandler: ((state: TeamsState) => void) | null = null;

  override onWillAppear(ev: WillAppearEvent<object>): void {
    const client = getBridgeClient();

    // Update state when it changes
    this.stateHandler = (state: TeamsState) => {
      ev.action.setState(state.handRaised ? 1 : 0);
    };

    client.onStateChange(this.stateHandler);

    // Set initial state
    const currentState = client.currentState;
    ev.action.setState(currentState.handRaised ? 1 : 0);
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

    client.sendCommand("toggleHand");
  }
}
