import { EventEmitter } from "node:events";
import net from "node:net";
import os from "node:os";

export type LanSwitchState = "ethernet" | "wifi" | "switching" | "off";

export interface StateSnapshot {
	type: "state";
	protocol: number;
	state: LanSwitchState;
	isSwitching: boolean;
	isElevated: boolean;
	pairConfigured: boolean;
	activeName: string | null;
	activeSpeed: string | null;
	pairAName: string | null;
	pairBName: string | null;
}

export interface IpcError {
	type: "error";
	code: string;
	message: string;
}

type ServerMessage = StateSnapshot | IpcError;

export interface LanSwitchIpcEvents {
	state: [snapshot: StateSnapshot];
	disconnected: [];
	error: [error: IpcError];
}

/**
 * Returns the same user-scoped Windows Named Pipe path computed by
 * LANSwitch.Services.IpcServer.GetPipeNameForCurrentUser().
 */
export function getPipePath(): string {
	let raw = "";
	try {
		raw = os.userInfo().username ?? "";
	} catch {
		raw = process.env.USERNAME ?? "";
	}
	const sanitized = raw.toLowerCase().replace(/[^a-z0-9_-]/g, "_");
	const pipeName = sanitized.length > 0 ? `LANSwitch_IPC_${sanitized}` : "LANSwitch_IPC";
	return `\\\\.\\pipe\\${pipeName}`;
}

export class LanSwitchIpcClient extends EventEmitter<LanSwitchIpcEvents> {
	private readonly pipePath: string;
	private socket: net.Socket | null = null;
	private reconnectTimer: NodeJS.Timeout | null = null;
	private buffer = "";
	private reconnectDelayMs = 500;
	private started = false;
	private disposed = false;
	private lastSnapshot: StateSnapshot | null = null;

	private static readonly MAX_RECONNECT_DELAY_MS = 3000;
	private static readonly MAX_BUFFER_BYTES = 65536;

	constructor(pipePath: string = getPipePath()) {
		super();
		this.pipePath = pipePath;
	}

	get connected(): boolean {
		return this.socket !== null && !this.socket.destroyed && this.socket.writable;
	}

	get currentState(): StateSnapshot | null {
		return this.lastSnapshot;
	}

	start(): void {
		if (this.started || this.disposed) return;
		this.started = true;
		this.connect();
	}

	swap(): boolean {
		return this.send({ type: "swap" });
	}

	requestState(): boolean {
		return this.send({ type: "getState" });
	}

	dispose(): void {
		if (this.disposed) return;
		this.disposed = true;

		if (this.reconnectTimer !== null) {
			clearTimeout(this.reconnectTimer);
			this.reconnectTimer = null;
		}

		const socket = this.socket;
		this.socket = null;
		if (socket) {
			socket.removeAllListeners();
			socket.destroy();
		}
		this.removeAllListeners();
	}

	private send(message: { type: "swap" | "getState" }): boolean {
		if (!this.connected || !this.socket) {
			return false;
		}
		try {
			this.socket.write(`${JSON.stringify(message)}\n`, "utf8");
			return true;
		} catch {
			return false;
		}
	}

	private connect(): void {
		if (this.disposed || this.socket !== null) return;

		const socket = net.createConnection(this.pipePath);
		socket.setEncoding("utf8");
		this.socket = socket;
		this.buffer = "";

		socket.on("connect", () => {
			this.reconnectDelayMs = 500;
			this.requestState();
		});

		socket.on("data", (chunk: string) => {
			this.buffer += chunk;
			if (this.buffer.length > LanSwitchIpcClient.MAX_BUFFER_BYTES) {
				socket.destroy();
				return;
			}

			let newlineIndex = this.buffer.indexOf("\n");
			while (newlineIndex !== -1) {
				const line = this.buffer.slice(0, newlineIndex).trim();
				this.buffer = this.buffer.slice(newlineIndex + 1);
				if (line.length > 0) {
					this.handleLine(line);
				}
				newlineIndex = this.buffer.indexOf("\n");
			}
		});

		socket.on("error", () => {
			// Connection errors (e.g. ENOENT when LANSwitch isn't running) trigger "close" and retry.
		});

		socket.on("close", () => {
			if (this.socket === socket) {
				this.socket = null;
			}
			const hadConnection = this.lastSnapshot !== null;
			this.lastSnapshot = null;
			this.buffer = "";
			if (hadConnection) {
				this.emit("disconnected");
			}
			this.scheduleReconnect();
		});
	}

	private handleLine(line: string): void {
		let parsed: unknown;
		try {
			parsed = JSON.parse(line);
		} catch {
			return;
		}

		if (typeof parsed !== "object" || parsed === null) {
			return;
		}

		const msg = parsed as Partial<ServerMessage>;
		if (msg.type === "state" && isValidLanSwitchState(msg.state)) {
			const snapshot = msg as StateSnapshot;
			this.lastSnapshot = snapshot;
			this.emit("state", snapshot);
		} else if (msg.type === "error" && typeof msg.code === "string") {
			this.emit("error", {
				type: "error",
				code: msg.code,
				message: typeof msg.message === "string" ? msg.message : ""
			});
		}
	}

	private scheduleReconnect(): void {
		if (this.disposed || this.reconnectTimer !== null) return;

		const delay = this.reconnectDelayMs;
		this.reconnectDelayMs = Math.min(
			this.reconnectDelayMs * 2,
			LanSwitchIpcClient.MAX_RECONNECT_DELAY_MS
		);

		this.reconnectTimer = setTimeout(() => {
			this.reconnectTimer = null;
			this.connect();
		}, delay);
	}
}

function isValidLanSwitchState(value: unknown): value is LanSwitchState {
	return value === "ethernet" || value === "wifi" || value === "switching" || value === "off";
}
