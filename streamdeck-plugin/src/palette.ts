/**
 * The colors of the keys and the touch strip, from the dark look of the application: they are LCDs on
 * a black device, so there is no light variant. The layouts in the plugin folder repeat the ones they
 * start with, which a test keeps in step.
 */
export const PALETTE = {
	background: "#1C1C1F",
	/** The key that leaves a board, a shade lighter than the others. */
	exitBackground: "#2C2C30",
	text: "#F5F5F7",
	secondaryText: "#A1A1A6",
	/** A ticket, and anything else in the accent as text. */
	accentText: "#5AAAFF",
	/** A bar in the accent. */
	accentFill: "#0A84FF",
	event: "#FFB340",
	running: "#30D158",
	error: "#FF6961",
	/** What is over, earlier, inactive or offline. */
	muted: "#636366",
	track: "#3A3A3C",
	/** Worked past the target, and the star of a favorite. */
	overtime: "#FF9F0A",
	targetMark: "#FFFFFF"
} as const;
