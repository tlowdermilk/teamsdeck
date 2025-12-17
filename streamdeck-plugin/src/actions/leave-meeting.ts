import {
  action,
  KeyDownEvent,
  SingletonAction,
} from "@elgato/streamdeck";
import { getBridgeClient } from "../services/bridge-client";

/**
 * Leave Meeting action for Microsoft Teams.
 */
@action({ UUID: "com.milkplanet.teamsdeck.leave-meeting" })
export class LeaveMeetingAction extends SingletonAction {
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

    if (!client.currentState.inMeeting) {
      // Not in a meeting, show alert
      ev.action.showAlert();
      return;
    }

    client.sendCommand("leaveMeeting");
    ev.action.showOk();
  }
}
