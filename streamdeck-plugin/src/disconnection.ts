import type { Disconnection } from "./client";
import { PALETTE } from "./palette.ts";

/**
 * What the dials and the paging key say without a state: offline is the usual state while WorkTracker
 * isn't running, so it is dimmed; a different version of the protocol needs the user to update.
 */
export function getDisconnectionText(disconnection: Disconnection): { text: string; color: string } {
	return disconnection === "incompatible"
		? { text: "Update", color: PALETTE.error }
		: { text: "Offline", color: PALETTE.muted };
}
