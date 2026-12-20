import streamDeck, {
	action,
	type KeyDownEvent,
	SingletonAction,
	type WillAppearEvent
} from "@elgato/streamdeck";
import { type LanSwitchIpcClient, type LanSwitchState } from "../ipc-client.js";

type VisualState = LanSwitchState | "disconnected";

const STATE_IMAGES: Record<VisualState, string> = {
	ethernet: "imgs/actions/switch/state-eth",
	wifi: "imgs/actions/switch/state-wifi",
	switching: "imgs/actions/switch/state-switching",
	off: "imgs/actions/switch/state-off",
	disconnected: "imgs/actions/switch/state-disconnected"
};

@action({ UUID: "io.github.davidfs23.lanswitch.switch" })
export class SwitchAction extends SingletonAction {
	private readonly ipc: LanSwitchIpcClient;
	private currentVisual: VisualState = "disconnected";
	private lastTriggeredActionId: string | null = null;

	constructor(ipc: LanSwitchIpcClient) {
		super();
		this.ipc = ipc;

		this.ipc.on("state", (snapshot) => {
			this.currentVisual = snapshot.state;
			void this.applyImageToAll(this.currentVisual);
		});

		this.ipc.on("disconnected", () => {
			this.currentVisual = "disconnected";
			void this.applyImageToAll(this.currentVisual);
		});

		this.ipc.on("error", (err) => {
			streamDeck.logger.warn(`LANSwitch IPC error (${err.code}): ${err.message}`);
			void this.showAlertForLastTrigger();
		});
	}

	override async onWillAppear(ev: WillAppearEvent): Promise<void> {
		this.ipc.start();
		const snapshot = this.ipc.currentState;
		this.currentVisual = snapshot ? snapshot.state : "disconnected";
		if (ev.action.isKey()) {
			await ev.action.setImage(STATE_IMAGES[this.currentVisual]);
		}
	}

	override async onKeyDown(ev: KeyDownEvent): Promise<void> {
		this.lastTriggeredActionId = ev.action.id;
		if (!this.ipc.swap()) {
			streamDeck.logger.warn("LANSwitch is not running or IPC pipe is unavailable.");
			await ev.action.showAlert();
		}
	}

	private async applyImageToAll(visual: VisualState): Promise<void> {
		const image = STATE_IMAGES[visual];
		const updates: Promise<void>[] = [];
		for (const item of this.actions) {
			if (!item.isKey()) continue;
			updates.push(
				item.setImage(image).catch((err: unknown) => {
					streamDeck.logger.debug(`Failed to update key image: ${String(err)}`);
				})
			);
		}
		await Promise.all(updates);
	}

	private async showAlertForLastTrigger(): Promise<void> {
		const targetId = this.lastTriggeredActionId;
		this.lastTriggeredActionId = null;

		for (const item of this.actions) {
			if (!item.isKey()) continue;
			if (targetId === null || item.id === targetId) {
				await item.showAlert().catch(() => {});
			}
		}
	}
}
