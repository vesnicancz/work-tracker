import assert from "node:assert/strict";
import { describe, it } from "node:test";

import { KeyBoard } from "../src/key-board.ts";
import { getBackKeyView, getCurrentWork, getEmptyKeyView, getFavoriteKeyView, getNextKeyView, getSuggestionKeyView, isActiveFavorite, isActiveSuggestion, renderKeyImage, wrapText } from "../src/key-view.ts";
import { PALETTE } from "../src/palette.ts";
import { readSuggestions } from "../src/suggestion-board.ts";

const ticket = { title: "Fix login", ticketId: "PROJ-1", startTime: null, endTime: null, source: "Jira" };
const event = { title: "Standup", ticketId: null, startTime: "2026-11-04T10:30:00+01:00", endTime: "2026-11-04T11:00:00+01:00", source: "O365 Calendar" };

function decode(image) {
	const [prefix, payload] = image.split(",");
	assert.equal(prefix, "data:image/svg+xml;base64");
	return Buffer.from(payload, "base64").toString("utf8");
}

async function loadedBoard(items, failedSources = [], pageSize = 6) {
	const board = new KeyBoard(async () => ({ success: true, error: null, suggestions: { items, failedSources } }), readSuggestions);
	board.setPageSize(pageSize);
	await board.load(new Date("2026-11-04T09:00:00+01:00"));
	return board;
}

describe("wrapText", () => {
	it("keeps short text on one line", () => {
		assert.deepEqual(wrapText("Fix login", 12, 3), ["Fix login"]);
	});

	it("wraps at words", () => {
		assert.deepEqual(wrapText("Oprava chyby v přihlášení", 12, 3), ["Oprava chyby", "v přihlášení"]);
	});

	it("breaks a word too long for a line", () => {
		assert.deepEqual(wrapText("abcdefghij", 4, 3), ["abcd", "efgh", "ij"]);
	});

	it("marks text that did not fit", () => {
		assert.deepEqual(wrapText("one two three four", 5, 2), ["one", "two…"]);
	});

	it("is empty for blank text", () => {
		assert.deepEqual(wrapText("   ", 12, 3), []);
	});
});

describe("getSuggestionKeyView", () => {
	it("heads a ticket with its ID", () => {
		assert.equal(getSuggestionKeyView(ticket, false).heading.text, "PROJ-1");
	});

	it("heads an event with its local time", () => {
		assert.equal(getSuggestionKeyView(event, false).heading.text, "10:30");
	});

	it("tells events and tickets apart by an icon, not by color alone", () => {
		assert.deepEqual(getSuggestionKeyView(ticket, false).icon, { symbol: "ticket", color: PALETTE.accentText });
		assert.deepEqual(getSuggestionKeyView(event, false).icon, { symbol: "calendar", color: PALETTE.event });
		assert.equal(getSuggestionKeyView(ticket, false).heading.color, PALETTE.accentText);
		assert.equal(getSuggestionKeyView(event, false).heading.color, PALETTE.event);
	});

	it("marks the running work in green, with the bar along the bottom", () => {
		const running = getSuggestionKeyView(ticket, true);

		assert.equal(running.heading.color, PALETTE.running);
		assert.equal(running.lines[0].color, PALETTE.running);
		assert.equal(running.isRunning, true);
		assert.equal(getSuggestionKeyView(ticket, false).isRunning, false);
	});

	it("dims an event that is over, icon too, unless it is the running work", () => {
		const over = getSuggestionKeyView(event, false, true);

		assert.equal(over.heading.color, PALETTE.muted);
		assert.equal(over.lines[0].color, PALETTE.muted);
		assert.equal(over.icon.color, PALETTE.muted);
		assert.equal(getSuggestionKeyView(event, true, true).heading.color, PALETTE.running);
	});

	it("has no heading and no icon without a time or ticket", () => {
		const view = getSuggestionKeyView({ ...ticket, ticketId: null }, false);

		assert.equal(view.heading, null);
		assert.equal(view.icon, null);
	});

	it("ends the third line before the icon in the corner", () => {
		const title = "Oprava chyby v přihlášení na serveru";

		assert.deepEqual(getSuggestionKeyView({ ...ticket, title }, false).lines.map((line) => line.text), ["Oprava chyby", "v přihlášení", "na serve…"]);
		assert.equal(getSuggestionKeyView({ ...ticket, ticketId: null, title }, false).lines[2].text, "na serveru", "without an icon the line keeps its length");
	});

	it("shortens a ticket ID to what fits the key, ellipsis included, by the width of its characters", () => {
		const heading = (ticketId) => getSuggestionKeyView({ ...ticket, ticketId }, false).heading.text;

		assert.equal(heading("WORKTRACK-1234"), "WORKT…");
		assert.equal(heading("PROJ-123"), "PROJ-123");
		assert.equal(heading("DEV-12345"), "DEV-12…");
		assert.equal(heading("ČEZ-1234"), "ČEZ-1234", "a letter with a diacritic is as wide as the letter");
	});
});

describe("getCurrentWork", () => {
	const tracked = { ticketId: "PROJ-1", description: "Fix login", startedAt: "2026-11-04T09:00:00+01:00" };
	const meeting = { ticketId: null, description: "Standup", startTime: "2026-11-04T10:30:00+01:00", endTime: "2026-11-04T11:00:00+01:00" };

	it("is the tracked work, else the scheduled work", () => {
		assert.equal(getCurrentWork({ activeWork: tracked, scheduledWork: null, lastWork: null }), tracked);
		assert.equal(getCurrentWork({ activeWork: null, scheduledWork: meeting, lastWork: null }), meeting);
	});

	it("is nothing when idle or offline", () => {
		assert.equal(getCurrentWork({ activeWork: null, scheduledWork: null, lastWork: tracked }), null);
		assert.equal(getCurrentWork(null), null);
	});
});

describe("isActiveSuggestion", () => {
	const work = { ticketId: "PROJ-1", description: "Fix login", startedAt: "2026-11-04T09:00:00+01:00" };

	it("matches the same ticket and title", () => {
		assert.equal(isActiveSuggestion(ticket, work), true);
	});

	it("does not match other work or none", () => {
		assert.equal(isActiveSuggestion(ticket, { ...work, ticketId: "PROJ-2" }), false);
		assert.equal(isActiveSuggestion(ticket, null), false);
	});

	it("matches an event without a ticket by its title", () => {
		assert.equal(isActiveSuggestion(event, { ...work, ticketId: null, description: "Standup" }), true);
	});
});

describe("getFavoriteKeyView", () => {
	const favorite = { name: "Support", ticketId: "PROJ-2", description: "Helping out", showAsTemplate: false };

	it("heads a favorite with its ticket and shows its name, with a star", () => {
		const view = getFavoriteKeyView(favorite, false);

		assert.equal(view.heading.text, "PROJ-2");
		assert.equal(view.heading.color, PALETTE.accentText);
		assert.deepEqual(view.lines.map((line) => line.text), ["Support"]);
		assert.deepEqual(view.icon, { symbol: "star", color: PALETTE.overtime, filled: true });
	});

	it("has no heading without a ticket", () => {
		assert.equal(getFavoriteKeyView({ ...favorite, ticketId: null }, false).heading, null);
	});

	it("marks the running work", () => {
		const running = getFavoriteKeyView(favorite, true);

		assert.equal(running.heading.color, PALETTE.running);
		assert.equal(running.lines[0].color, PALETTE.running);
		assert.equal(running.isRunning, true);
	});

	it("tells a template, which opens a dialog, by its pen and the dots after its name", () => {
		const template = getFavoriteKeyView({ ...favorite, showAsTemplate: true }, false);

		assert.deepEqual(template.icon, { symbol: "file-pen", color: PALETTE.secondaryText });
		assert.deepEqual(template.lines.map((line) => line.text), ["Support…"]);
		assert.deepEqual(getFavoriteKeyView({ ...favorite, name: "Meeting…", showAsTemplate: true }, false).lines.map((line) => line.text), ["Meeting…"]);
	});
});

describe("isActiveFavorite", () => {
	const favorite = { name: "Support", ticketId: "PROJ-2", description: "Helping out", showAsTemplate: false };
	const work = { ticketId: "PROJ-2", description: "Helping out", startedAt: "2026-11-04T09:00:00+01:00" };

	it("matches the same ticket and description, not the name", () => {
		assert.equal(isActiveFavorite(favorite, work), true);
		assert.equal(isActiveFavorite(favorite, { ...work, description: "Support" }), false);
	});

	it("matches values that are missing on both sides", () => {
		assert.equal(isActiveFavorite({ ...favorite, description: null }, { ...work, description: null }), true);
	});

	it("does not match other work or none", () => {
		assert.equal(isActiveFavorite(favorite, { ...work, ticketId: "PROJ-3" }), false);
		assert.equal(isActiveFavorite(favorite, null), false);
	});

	it("never takes a template for the running work", () => {
		assert.equal(isActiveFavorite({ ...favorite, showAsTemplate: true }, work), false);
	});
});

describe("getNextKeyView", () => {
	const texts = (view) => view.lines.map((line) => line.text);

	it("says it is loading", () => {
		const view = getNextKeyView(new KeyBoard(async () => ({ success: true }), readSuggestions), "lightbulb", null);

		assert.equal(view.icon.symbol, "loader");
		assert.deepEqual(texts(view), ["Loading"]);
	});

	it("says when loading failed", async () => {
		const board = new KeyBoard(async () => ({ success: false, error: "Not connected." }), readSuggestions);
		await board.load();
		const view = getNextKeyView(board, "lightbulb", null);

		assert.deepEqual(view.icon, { symbol: "circle-exclamation-point", color: PALETTE.error });
		assert.deepEqual(texts(view), ["Failed"]);
	});

	it("says when there is nothing to show, with the icon of the board, dimmed", async () => {
		const view = getNextKeyView(await loadedBoard([]), "star", null);

		assert.deepEqual(view.icon, { symbol: "star", color: PALETTE.muted });
		assert.deepEqual(texts(view), ["None"]);
	});

	it("shows the page and offers more", async () => {
		const view = getNextKeyView(await loadedBoard([ticket, ticket], [], 1), "lightbulb", null);

		assert.deepEqual(view.icon, { symbol: "chevron-right", color: PALETTE.accentText });
		assert.deepEqual(texts(view), ["1 / 2", "More"]);
	});

	it("does not offer more on a single page", async () => {
		assert.deepEqual(texts(getNextKeyView(await loadedBoard([ticket]), "lightbulb", null)), ["1 / 1"]);
	});

	it("names a source that failed under the page, while others loaded", async () => {
		const view = getNextKeyView(await loadedBoard([ticket, ticket], ["Jira"], 1), "lightbulb", null);

		assert.deepEqual(texts(view), ["1 / 2", "More", "! Jira"]);
		assert.equal(view.lines[2].color, PALETTE.error);
	});

	it("names each failed source while they fit, otherwise the first and how many more", async () => {
		assert.deepEqual(texts(getNextKeyView(await loadedBoard([ticket], ["Jira", "Tempo"]), "lightbulb", null)), ["1 / 1", "! Jira", "! Tempo"]);
		assert.deepEqual(texts(getNextKeyView(await loadedBoard([ticket, ticket], ["Jira", "Tempo"], 1), "lightbulb", null)), ["1 / 2", "More", "! Jira +1"]);
		assert.deepEqual(texts(getNextKeyView(await loadedBoard([ticket, ticket], ["O365 Calendar", "Jira", "Tempo"], 1), "lightbulb", null)), ["1 / 2", "More", "! O365 C… +2"]);
	});

	it("says which source failed when nothing else is there, in red as under a page", async () => {
		const view = getNextKeyView(await loadedBoard([], ["Jira"]), "lightbulb", null);

		assert.equal(view.icon.symbol, "circle-exclamation-point");
		assert.deepEqual(texts(view), ["Failed", "Jira"]);
		assert.equal(view.lines[1].color, PALETTE.error);
		assert.deepEqual(texts(getNextKeyView(await loadedBoard([], ["Jira", "Tempo"]), "lightbulb", null)), ["Failed", "Jira +1"]);
	});

	it("says it is offline, dimmed, as the dials do, whatever the board", async () => {
		const board = new KeyBoard(async () => ({ success: false, error: "WorkTracker is not connected." }), readSuggestions);
		await board.load();
		const view = getNextKeyView(board, "lightbulb", "offline");

		assert.deepEqual(view.icon, { symbol: "power", color: PALETTE.muted });
		assert.deepEqual(view.lines, [{ text: "Offline", color: PALETTE.muted }]);
		assert.deepEqual(texts(getNextKeyView(await loadedBoard([ticket]), "lightbulb", "offline")), ["Offline"]);
	});

	it("asks for an update when WorkTracker speaks another version", () => {
		const view = getNextKeyView(new KeyBoard(async () => ({ success: true }), readSuggestions), "lightbulb", "incompatible");

		assert.deepEqual(view.icon, { symbol: "triangle-alert", color: PALETTE.error });
		assert.deepEqual(view.lines, [{ text: "Update", color: PALETTE.error }]);
	});
});

describe("getBackKeyView", () => {
	it("leaves with a neutral arrow on a lighter key", () => {
		const view = getBackKeyView();

		assert.deepEqual(view.icon, { symbol: "arrow-left", color: PALETTE.secondaryText });
		assert.deepEqual(view.lines, [{ text: "Back", color: PALETTE.secondaryText }]);
		assert.ok(decode(renderKeyImage(view)).includes(`fill="${PALETTE.exitBackground}"`));
	});
});

describe("renderKeyImage", () => {
	const lines = (...texts) => ({ ...getEmptyKeyView(), lines: texts.map((text) => ({ text, color: "#FFFFFF" })) });

	it("escapes text from the sources", () => {
		const svg = decode(renderKeyImage(lines("R&D <sync>")));

		assert.ok(svg.includes("R&amp;D &lt;sync&gt;"));
		assert.ok(!svg.includes("<sync>"));
	});

	it("keeps Czech characters", () => {
		const svg = decode(renderKeyImage(lines("Přihlášení")));

		assert.ok(svg.includes("Přihlášení"));
	});

	it("draws an empty key on the background of the palette", () => {
		const svg = decode(renderKeyImage(getEmptyKeyView()));

		assert.ok(!svg.includes("<text"));
		assert.ok(svg.includes(`fill="${PALETTE.background}"`));
	});

	it("draws the icon of the kind in the corner and the bar of the running work", () => {
		const svg = decode(renderKeyImage(getFavoriteKeyView({ name: "Support", ticketId: null, description: null, showAsTemplate: false }, true)));

		assert.ok(svg.includes(`<g transform="translate(114 110) scale(0.8333333333333334)" fill="${PALETTE.overtime}" stroke="${PALETTE.overtime}"`), svg);
		assert.ok(svg.includes(`<rect y="136" width="144" height="8" fill="${PALETTE.running}"/>`));
	});

	it("centres a state under its icon", () => {
		const svg = decode(renderKeyImage(getBackKeyView()));

		assert.ok(svg.includes('<g transform="translate(48 16) scale(2)" fill="none"'));
		assert.ok(svg.includes('x="72" y="94" text-anchor="middle"'));
	});
});
