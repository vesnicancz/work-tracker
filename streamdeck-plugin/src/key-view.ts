import type { Disconnection } from "./client";
import { getDisconnectionText } from "./disconnection.ts";
import type { KeyBoard } from "./key-board";
import { PALETTE } from "./palette.ts";
import type { Favorite, RemoteState, Suggestion, WorkItem } from "./protocol";

type Work = Pick<WorkItem, "ticketId" | "description">;

const TEXT_COLOR = PALETTE.text;
const TICKET_COLOR = PALETTE.accentText;
const EVENT_COLOR = PALETTE.event;
const ACTIVE_COLOR = PALETTE.running;
const ERROR_COLOR = PALETTE.error;
const OVER_COLOR = PALETTE.muted;

const KEY_SIZE = 144;
const TEXT_INSET = 10;
const HEADING_SIZE = 26;
/** The heading may run up to the edge, as its width is an estimate on the safe side. */
const HEADING_MAX_WIDTH = KEY_SIZE - TEXT_INSET;
const LINE_MAX_CHARACTERS = 12;
/** The last line ends before the icon of the kind in the corner. */
const LAST_LINE_MAX_CHARACTERS = LINE_MAX_CHARACTERS - 3;
const MAX_LINES = 3;
/** Below the icon of a state key. */
const MAX_STATE_LINES = 3;
const FONT_FAMILY = "'SF Pro Text', 'Segoe UI', Helvetica, Arial, sans-serif";

/**
 * Lucide 1.89.0 (https://lucide.dev, ISC licence), as in the application: the path data of the icons in
 * their 24×24 grid, drawn as round-capped strokes.
 */
const ICONS = {
	"arrow-left": "M12 19l-7-7 7-7 M19 12H5",
	calendar: "M8 2v3 M16 2v3 M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2z M3 9h18",
	"chevron-right": "M9 18l6-6-6-6",
	"circle-exclamation-point": "M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0z M12 8L12 12 M12 16L12.01 16",
	"file-pen": "M12.659 22H18a2 2 0 0 0 2-2V8a2.4 2.4 0 0 0-.706-1.706l-3.588-3.588A2.4 2.4 0 0 0 14 2H6a2 2 0 0 0-2 2v9.34 M14 2v5a1 1 0 0 0 1 1h5 M10.378 12.622a1 1 0 0 1 3 3.003L8.36 20.637a2 2 0 0 1-.854.506l-2.867.837a.5.5 0 0 1-.62-.62l.836-2.869a2 2 0 0 1 .506-.853z",
	lightbulb: "M15 14c.2-1 .7-1.7 1.5-2.5 1-.9 1.5-2.2 1.5-3.5A6 6 0 0 0 6 8c0 1 .2 2.2 1.5 3.5.7.7 1.3 1.5 1.5 2.5 M9 18h6 M10 22h4",
	loader: "M12 2v4 M16.2 7.8l2.9-2.9 M18 12h4 M16.2 16.2l2.9 2.9 M12 18v4 M4.9 19.1l2.9-2.9 M2 12h4 M4.9 4.9l2.9 2.9",
	power: "M12 2v10 M18.4 6.6a9 9 0 1 1-12.77.04",
	star: "M11.525 2.295a.53.53 0 0 1 .95 0l2.31 4.679a2.12 2.12 0 0 0 1.595 1.16l5.166.756a.53.53 0 0 1 .294.904l-3.736 3.638a2.12 2.12 0 0 0-.611 1.878l.882 5.14a.53.53 0 0 1-.771.56l-4.618-2.428a2.12 2.12 0 0 0-1.973 0L6.396 21.01a.53.53 0 0 1-.77-.56l.881-5.139a2.12 2.12 0 0 0-.611-1.879L2.16 9.795a.53.53 0 0 1 .294-.906l5.165-.755a2.12 2.12 0 0 0 1.597-1.16z",
	"triangle-alert": "M21.73 18l-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3 M12 9v4 M12 17h.01",
	ticket: "M2 9a3 3 0 0 1 0 6v2a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-2a3 3 0 0 1 0-6V7a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2Z M13 5v2 M13 17v2 M13 11v2"
} as const;

export type KeySymbol = keyof typeof ICONS;

export type KeyIcon = {
	symbol: KeySymbol;
	color: string;
	filled?: boolean;
};

export type KeyLine = {
	text: string;
	color: string;
};

/**
 * A key of an item: a heading and lines at the top left, the icon of its kind in the bottom right
 * corner, so that the kind is not told by color alone, and the running work with a green bar along
 * the bottom edge.
 */
export type ItemKeyView = {
	layout: "item";
	heading: KeyLine | null;
	lines: KeyLine[];
	icon: KeyIcon | null;
	isRunning: boolean;
};

/**
 * A key that tells a state or turns the pages: a large icon in the middle and the lines centred below
 * it, the first of them bold, on the background of the keys unless it has its own.
 */
export type StateKeyView = {
	layout: "state";
	icon: KeyIcon;
	lines: KeyLine[];
	background?: string;
};

export type KeyView = ItemKeyView | StateKeyView;

/**
 * The work that counts as running: the tracked work, or else the scheduled work in progress.
 */
export function getCurrentWork(state: RemoteState | null | undefined): Work | null {
	return state?.activeWork ?? state?.scheduledWork ?? null;
}

export function isActiveSuggestion(suggestion: Suggestion, activeWork: Work | null | undefined): boolean {
	return !!activeWork && activeWork.ticketId === suggestion.ticketId && activeWork.description === suggestion.title;
}

/**
 * What a key shows for a suggestion: when it is, or which ticket, and the title below. An event has a
 * calendar in the corner and its time in amber, a ticket a ticket and its key in the accent. An event
 * that is over is dimmed, as in the application's dialog.
 */
export function getSuggestionKeyView(suggestion: Suggestion, isActive: boolean, isOver: boolean = false): ItemKeyView {
	const isEvent = suggestion.startTime !== null;
	const kindColor = isOver && !isActive ? OVER_COLOR : isEvent ? EVENT_COLOR : TICKET_COLOR;
	const headingColor = isActive ? ACTIVE_COLOR : kindColor;
	const lineColor = isActive ? ACTIVE_COLOR : isOver ? OVER_COLOR : TEXT_COLOR;
	const heading = getHeading(suggestion);
	const icon: KeyIcon | null = isEvent
		? { symbol: "calendar", color: kindColor }
		: suggestion.ticketId ? { symbol: "ticket", color: kindColor } : null;

	return {
		layout: "item",
		heading: heading ? { text: fitHeading(heading), color: headingColor } : null,
		lines: wrapLines(suggestion.title, icon !== null).map((text) => ({ text, color: lineColor })),
		icon,
		isRunning: isActive
	};
}

/**
 * A template only opens a dialog, so it never counts as the running work.
 */
export function isActiveFavorite(favorite: Favorite, activeWork: Work | null | undefined): boolean {
	return !favorite.showAsTemplate && !!activeWork && activeWork.ticketId === favorite.ticketId && activeWork.description === favorite.description;
}

/**
 * What a key shows for a favorite: its ticket, if it has one, and its name below, with a star in the
 * corner. A template has a pen instead and three dots after its name, because a press on it opens a
 * dialog in the application rather than starting work.
 */
export function getFavoriteKeyView(favorite: Favorite, isActive: boolean): ItemKeyView {
	const headingColor = isActive ? ACTIVE_COLOR : TICKET_COLOR;
	const lineColor = isActive ? ACTIVE_COLOR : TEXT_COLOR;
	const name = favorite.showAsTemplate && !/(…|\.\.\.)$/.test(favorite.name.trim()) ? `${favorite.name.trim()}…` : favorite.name;

	return {
		layout: "item",
		heading: favorite.ticketId ? { text: fitHeading(favorite.ticketId), color: headingColor } : null,
		lines: wrapLines(name, true).map((text) => ({ text, color: lineColor })),
		icon: favorite.showAsTemplate
			? { symbol: "file-pen", color: PALETTE.secondaryText }
			: { symbol: "star", color: PALETTE.overtime, filled: true },
		isRunning: isActive
	};
}

export function getEmptyKeyView(): ItemKeyView {
	return { layout: "item", heading: null, lines: [], icon: null, isRunning: false };
}

/**
 * The key that turns the pages, which also tells how loading went: the page, and below it the sources
 * that failed while others loaded. With nothing to show it says why, with the icon of the board.
 * Without a connection to WorkTracker it says that instead, as the dials do.
 */
export function getNextKeyView(board: KeyBoard<unknown>, emptySymbol: KeySymbol, disconnection: Disconnection | null): StateKeyView {
	if (disconnection !== null) {
		const { text, color } = getDisconnectionText(disconnection);
		return { layout: "state", icon: { symbol: disconnection === "incompatible" ? "triangle-alert" : "power", color }, lines: [{ text, color }] };
	}

	if (board.status === "loading") {
		return { layout: "state", icon: { symbol: "loader", color: TEXT_COLOR }, lines: [{ text: "Loading", color: TEXT_COLOR }] };
	}

	if (board.status === "failed") {
		return { layout: "state", icon: { symbol: "circle-exclamation-point", color: ERROR_COLOR }, lines: [{ text: "Failed", color: ERROR_COLOR }] };
	}

	if (board.itemCount === 0) {
		return board.failedSources.length > 0
			? {
				layout: "state",
				icon: { symbol: "circle-exclamation-point", color: ERROR_COLOR },
				lines: [{ text: "Failed", color: ERROR_COLOR }, ...getFailureLines(board.failedSources, "", 1)]
			}
			: { layout: "state", icon: { symbol: emptySymbol, color: OVER_COLOR }, lines: [{ text: "None", color: OVER_COLOR }] };
	}

	const lines = [
		{ text: `${board.page + 1} / ${board.pageCount}`, color: TEXT_COLOR },
		...(board.pageCount > 1 ? [{ text: "More", color: PALETTE.secondaryText }] : [])
	];

	return {
		layout: "state",
		icon: { symbol: "chevron-right", color: PALETTE.accentText },
		lines: [...lines, ...getFailureLines(board.failedSources, "! ", MAX_STATE_LINES - lines.length)]
	};
}

/**
 * The failed sources in red, a line each while they fit, otherwise the first with the count of the rest.
 */
function getFailureLines(sources: readonly string[], prefix: string, maxLines: number): KeyLine[] {
	if (sources.length <= maxLines) {
		return sources.map((source) => ({ text: truncate(`${prefix}${source}`, LINE_MAX_CHARACTERS), color: ERROR_COLOR }));
	}

	const rest = ` +${sources.length - 1}`;
	return [{ text: `${truncate(`${prefix}${sources[0]}`, LINE_MAX_CHARACTERS - rest.length)}${rest}`, color: ERROR_COLOR }];
}

/**
 * The key that leaves a board: neutral on a lighter key, so that it is not taken for the paging key in
 * the accent next to it.
 */
export function getBackKeyView(): StateKeyView {
	return {
		layout: "state",
		icon: { symbol: "arrow-left", color: PALETTE.secondaryText },
		lines: [{ text: "Back", color: PALETTE.secondaryText }],
		background: PALETTE.exitBackground
	};
}

function wrapLines(text: string, hasIcon: boolean): string[] {
	const lines = wrapText(text, LINE_MAX_CHARACTERS, MAX_LINES);
	if (!hasIcon || lines.length < MAX_LINES || lines[MAX_LINES - 1].length <= LAST_LINE_MAX_CHARACTERS) {
		return lines;
	}

	const last = lines[MAX_LINES - 1];
	lines[MAX_LINES - 1] = `${last.slice(0, LAST_LINE_MAX_CHARACTERS - 1).trimEnd()}…`;
	return lines;
}

export function wrapText(text: string, maxCharacters: number, maxLines: number): string[] {
	const lines: string[] = [];
	let line = "";

	for (const word of text.trim().split(/\s+/).filter((part) => part.length > 0)) {
		let rest = word;

		if (line.length > 0 && line.length + 1 + rest.length <= maxCharacters) {
			line += ` ${rest}`;
			continue;
		}

		if (line.length > 0) {
			lines.push(line);
		}

		while (rest.length > maxCharacters) {
			lines.push(rest.slice(0, maxCharacters));
			rest = rest.slice(maxCharacters);
		}

		line = rest;
	}

	if (line.length > 0) {
		lines.push(line);
	}

	if (lines.length <= maxLines) {
		return lines;
	}

	const kept = lines.slice(0, maxLines);
	kept[maxLines - 1] = `${kept[maxLines - 1].slice(0, maxCharacters - 1)}…`;
	return kept;
}

/**
 * As a data URI, because key images are the only way to lay out text on a key. Base64, so that the
 * characters of a title cannot get lost on the way.
 */
export function renderKeyImage(view: KeyView): string {
	const background = view.layout === "state" && view.background ? view.background : PALETTE.background;
	const parts = [`<rect width="${KEY_SIZE}" height="${KEY_SIZE}" fill="${background}"/>`];

	if (view.layout === "state") {
		parts.push(renderIcon(view.icon, (KEY_SIZE - 48) / 2, 16, 48, 1.5));
		view.lines.forEach((line, index) => parts.push(renderText(line, KEY_SIZE / 2, 94 + index * 22, index === 0 ? 24 : 18, index === 0 ? 600 : 400, "middle")));
	} else {
		let baseline = 38;

		if (view.heading) {
			parts.push(renderText(view.heading, TEXT_INSET, baseline, HEADING_SIZE, 700));
			baseline += 34;
		}

		for (const line of view.lines) {
			parts.push(renderText(line, TEXT_INSET, baseline, 22, 400));
			baseline += 28;
		}

		if (view.icon) {
			parts.push(renderIcon(view.icon, KEY_SIZE - 10 - 20, KEY_SIZE - 14 - 20, 20, 2));
		}

		if (view.isRunning) {
			parts.push(`<rect y="${KEY_SIZE - 8}" width="${KEY_SIZE}" height="8" fill="${PALETTE.running}"/>`);
		}
	}

	const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${KEY_SIZE}" height="${KEY_SIZE}" viewBox="0 0 ${KEY_SIZE} ${KEY_SIZE}">${parts.join("")}</svg>`;
	return `data:image/svg+xml;base64,${Buffer.from(svg, "utf8").toString("base64")}`;
}

function getHeading(suggestion: Suggestion): string | null {
	// Sent with the local offset, so the digits in the text are already the local time
	return suggestion.startTime !== null ? suggestion.startTime.slice(11, 16) : suggestion.ticketId;
}

/**
 * As much of the heading as fits the key, so that its ellipsis isn't cut off at the edge: ticket keys in
 * capitals are much wider than the same number of other characters.
 */
function fitHeading(text: string): string {
	if (getHeadingWidth(text) <= HEADING_MAX_WIDTH) {
		return text;
	}

	const characters = [...text];
	while (characters.length > 0 && getHeadingWidth(`${characters.join("")}…`) > HEADING_MAX_WIDTH) {
		characters.pop();
	}

	return `${characters.join("").trimEnd()}…`;
}

/**
 * The characters of the heading by their width in hundredths of the font size: the wider of Segoe UI Bold
 * and Arial Bold, rounded up. A letter with a diacritic is as wide as the letter, anything else counts as
 * the widest.
 */
const HEADING_WIDTHS = new Map(Object.entries({
	30: " ',.ijl",
	35: "!:;I`|",
	40: "()-[]frt{}",
	45: "/\\",
	50: "\"*z",
	60: "#$0123456789J_aceksvxy",
	65: "?FLTZbdghnopqu",
	70: "EPSVXY",
	75: "+<=>ABCDKRU^~",
	80: "GHNOQw",
	85: "&",
	90: "%",
	95: "m",
	100: "@MW…"
}).flatMap(([width, characters]) => [...characters].map((character) => [character, Number(width) / 100] as const)));

function getHeadingWidth(text: string): number {
	return [...text].reduce((width, character) => width + (HEADING_WIDTHS.get(character.normalize("NFD")[0]) ?? 1) * HEADING_SIZE, 0);
}

function truncate(text: string, maxCharacters: number): string {
	return text.length > maxCharacters ? `${text.slice(0, maxCharacters - 1)}…` : text;
}

function renderText(line: KeyLine, x: number, baseline: number, size: number, weight: number, anchor: "start" | "middle" = "start"): string {
	return `<text x="${x}" y="${baseline}" text-anchor="${anchor}" font-family="${FONT_FAMILY}" font-size="${size}" font-weight="${weight}" fill="${line.color}">${escapeXml(line.text)}</text>`;
}

/**
 * A Lucide icon of the given size, with its stroke in the 24×24 grid of the icon.
 */
function renderIcon(icon: KeyIcon, x: number, y: number, size: number, strokeWidth: number): string {
	const fill = icon.filled ? icon.color : "none";
	return `<g transform="translate(${x} ${y}) scale(${size / 24})" fill="${fill}" stroke="${icon.color}" stroke-width="${strokeWidth}" stroke-linecap="round" stroke-linejoin="round"><path d="${ICONS[icon.symbol]}"/></g>`;
}

function escapeXml(text: string): string {
	return text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
}
