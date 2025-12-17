import {
  action,
  KeyDownEvent,
  SingletonAction,
  WillAppearEvent,
  DidReceiveSettingsEvent,
} from "@elgato/streamdeck";
import { getBridgeClient } from "../services/bridge-client";

interface ReactionSettings {
  reactionType?: string;
}

const REACTION_IMAGES: Record<string, string> = {
  like: "imgs/reactions/like",
  love: "imgs/reactions/love",
  applause: "imgs/reactions/applause",
  laugh: "imgs/reactions/laugh",
  surprised: "imgs/reactions/surprised",
};

/**
 * Reaction action for Microsoft Teams.
 */
@action({ UUID: "com.milkplanet.teamsdeck.reaction" })
export class ReactionAction extends SingletonAction<ReactionSettings> {
  override onWillAppear(ev: WillAppearEvent<ReactionSettings>): void {
    // Update button image based on selected reaction type
    const reactionType = ev.payload.settings?.reactionType || "like";
    this.updateImage(ev.action, reactionType);
  }

  override onDidReceiveSettings(
    ev: DidReceiveSettingsEvent<ReactionSettings>
  ): void {
    const reactionType = ev.payload.settings?.reactionType || "like";
    this.updateImage(ev.action, reactionType);
  }

  override onKeyDown(ev: KeyDownEvent<ReactionSettings>): void {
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
      ev.action.showAlert();
      return;
    }

    const reactionType = ev.payload.settings?.reactionType || "like";
    client.sendCommand("reaction", reactionType);
    ev.action.showOk();
  }

  private updateImage(
    actionInstance: { setImage(image: string): Promise<void> },
    reactionType: string
  ): void {
    const image = REACTION_IMAGES[reactionType] || REACTION_IMAGES.like;
    actionInstance.setImage(image);
  }
}
