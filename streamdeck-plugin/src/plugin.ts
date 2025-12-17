import streamDeck, { LogLevel } from "@elgato/streamdeck";
import { getBridgeClient } from "./services/bridge-client";

// Import actions to register them
import { ToggleMuteAction } from "./actions/toggle-mute";
import { ToggleCameraAction } from "./actions/toggle-camera";
import { ToggleHandAction } from "./actions/toggle-hand";
import { LeaveMeetingAction } from "./actions/leave-meeting";
import { ReactionAction } from "./actions/reaction";

// Set up logging
streamDeck.logger.setLevel(LogLevel.DEBUG);

// Register actions
streamDeck.actions.registerAction(new ToggleMuteAction());
streamDeck.actions.registerAction(new ToggleCameraAction());
streamDeck.actions.registerAction(new ToggleHandAction());
streamDeck.actions.registerAction(new LeaveMeetingAction());
streamDeck.actions.registerAction(new ReactionAction());

// Connect to the TeamsDeck Bridge
const bridgeClient = getBridgeClient();

bridgeClient.onConnected(() => {
  streamDeck.logger.info("Connected to TeamsDeck Bridge");
});

bridgeClient.onDisconnected(() => {
  streamDeck.logger.warn("Disconnected from TeamsDeck Bridge");
});

bridgeClient.onError((error: Error) => {
  streamDeck.logger.error(`Bridge client error: ${error.message}`);
});

bridgeClient.onStateChange((state) => {
  streamDeck.logger.debug(`Teams state updated: ${JSON.stringify(state)}`);
});

// Start connection to bridge
bridgeClient.connect();

// Connect to Stream Deck
streamDeck.connect();
