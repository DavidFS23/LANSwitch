import streamDeck from "@elgato/streamdeck";
import { SwitchAction } from "./actions/switch-action.js";
import { LanSwitchIpcClient } from "./ipc-client.js";

streamDeck.logger.setLevel("info");

const ipcClient = new LanSwitchIpcClient();
streamDeck.actions.registerAction(new SwitchAction(ipcClient));

ipcClient.start();
streamDeck.connect();
