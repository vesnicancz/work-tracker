import net from "node:net";

import type { Command, CommandArguments, CommandResult, RemoteState, ServerMessage } from "./protocol";

/**
 * Raised, here and in RemoteControlProtocol.cs, by a change the other side can't cope with.
 */
export const PROTOCOL_VERSION = 1;

const RECONNECT_DELAY_MS = 2000;
const COMMAND_TIMEOUT_MS = 10000;

// Longer than WorkTracker's own limit, so that a slow suggestion plugin gets reported from there
const SUGGESTIONS_TIMEOUT_MS = 30000;

/**
 * Why there is no state: WorkTracker isn't there, or it speaks another version of the protocol.
 */
export type Disconnection = "offline" | "incompatible";

type StateListener = (state: RemoteState | null) => void;

type PendingCommand = {
	resolve: (result: CommandResult) => void;
	timeout: NodeJS.Timeout;
};

/**
 * The connection to WorkTracker. Keeps reconnecting for as long as it runs, because either side can
 * start first and WorkTracker comes and goes with the user. Commands never reject: anything that goes
 * wrong is a failed result, which the action shows the same way as a refusal from WorkTracker.
 */
export class WorkTrackerClient {
	readonly #pipePath: string;
	readonly #pending = new Map<number, PendingCommand>();
	readonly #listeners: StateListener[] = [];

	#socket: net.Socket | null = null;
	#reconnectTimer: NodeJS.Timeout | null = null;
	#buffer = "";
	#nextId = 1;
	#stopped = false;
	#incompatible = false;

	state: RemoteState | null = null;

	constructor(pipePath: string) {
		this.#pipePath = pipePath;
	}

	/**
	 * What is wrong while there is no state. Listeners hear of a change to it as a change to no state.
	 */
	get disconnection(): Disconnection {
		return this.#incompatible ? "incompatible" : "offline";
	}

	onStateChanged(listener: StateListener): void {
		this.#listeners.push(listener);
	}

	start(): void {
		this.#connect();
	}

	stop(): void {
		this.#stopped = true;
		if (this.#reconnectTimer) {
			clearTimeout(this.#reconnectTimer);
		}
		this.#socket?.destroy();
	}

	getSuggestions(): Promise<CommandResult> {
		return this.send("getSuggestions", {}, SUGGESTIONS_TIMEOUT_MS);
	}

	getFavorites(): Promise<CommandResult> {
		return this.send("getFavorites");
	}

	getWorkedTime(date: string, period: "day" | "week"): Promise<CommandResult> {
		return this.send("getWorkedTime", { date, period });
	}

	send(command: Command, args: CommandArguments = {}, timeoutMs: number = COMMAND_TIMEOUT_MS): Promise<CommandResult> {
		if (this.#incompatible) {
			return Promise.resolve({ success: false, error: "WorkTracker and this plugin are different versions. Update both." });
		}

		const socket = this.#socket;
		if (!socket || this.state === null) {
			return Promise.resolve({ success: false, error: "WorkTracker is not connected." });
		}

		return new Promise((resolve) => {
			const id = this.#nextId++;
			const timeout = setTimeout(() => {
				this.#pending.delete(id);
				resolve({ success: false, error: "WorkTracker did not respond." });
			}, timeoutMs);

			this.#pending.set(id, { resolve, timeout });
			socket.write(`${JSON.stringify({ id, command, ...args })}\n`);
		});
	}

	#connect(): void {
		const socket = net.connect({ path: this.#pipePath });
		socket.setEncoding("utf8");
		this.#socket = socket;
		this.#buffer = "";

		socket.on("data", (chunk: string) => this.#onData(chunk));

		// Expected whenever WorkTracker is not running; "close" follows and schedules the retry.
		socket.on("error", () => {});

		socket.on("close", () => this.#onClose());
	}

	#onData(chunk: string): void {
		this.#buffer += chunk;

		let newline: number;
		while ((newline = this.#buffer.indexOf("\n")) >= 0) {
			const line = this.#buffer.slice(0, newline);
			this.#buffer = this.#buffer.slice(newline + 1);
			this.#onLine(line);
		}
	}

	#onLine(line: string): void {
		let message: ServerMessage;
		try {
			message = JSON.parse(line) as ServerMessage;
		} catch {
			// Thrown here it would take the whole plugin down. A command waiting for it times out.
			return;
		}

		this.#onMessage(message);
	}

	#onMessage(message: ServerMessage): void {
		if (message.type === "state") {
			if (message.protocol !== undefined && message.protocol !== PROTOCOL_VERSION) {
				if (!this.#incompatible) {
					this.#incompatible = true;
					this.#setState(null);
				}
				return;
			}

			const { activeWork, scheduledWork, lastWork, workedTime, pomodoro } = message;
			this.#setState({ activeWork, scheduledWork: scheduledWork ?? null, lastWork, workedTime: workedTime ?? null, pomodoro, receivedAt: Date.now() });
			return;
		}

		const pending = message.id === null ? undefined : this.#pending.get(message.id);
		if (pending && message.id !== null) {
			this.#pending.delete(message.id);
			clearTimeout(pending.timeout);
			const { type: _type, id: _id, ...result } = message;
			pending.resolve(result);
		}
	}

	#onClose(): void {
		const wasIncompatible = this.#incompatible;
		this.#socket = null;
		this.#incompatible = false;

		for (const pending of this.#pending.values()) {
			clearTimeout(pending.timeout);
			pending.resolve({ success: false, error: "WorkTracker disconnected." });
		}
		this.#pending.clear();

		if (this.state !== null || wasIncompatible) {
			this.#setState(null);
		}

		if (!this.#stopped) {
			this.#reconnectTimer = setTimeout(() => this.#connect(), RECONNECT_DELAY_MS);
		}
	}

	#setState(state: RemoteState | null): void {
		this.state = state;
		for (const listener of this.#listeners) {
			listener(state);
		}
	}
}
