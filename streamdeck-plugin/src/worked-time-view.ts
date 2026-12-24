import type { Disconnection } from "./client";
import { addDays, formatMonthDay, getCalendarDaysBetween, parseDateString, startOfDay, startOfWeek, toDateString, WEEKDAYS } from "./dates.ts";
import { getDisconnectionText } from "./disconnection.ts";
import { PALETTE } from "./palette.ts";
import type { RemoteState, WorkedTimeSummary } from "./protocol";

const RUNNING_COLOR = PALETTE.running;
const IDLE_COLOR = PALETTE.text;
const OFFLINE_COLOR = PALETTE.muted;
const EARLIER_COLOR = PALETTE.muted;

const BAR_WIDTH = 176;
const BAR_HEIGHT = 16;
const TRACK_HEIGHT = 8;

/** How far back the dial goes: the day this many days ago, or the week it belongs to. */
export const HISTORY_DAYS = 14;

export type WorkedTimePeriod = "today" | "week";

/**
 * What the dial shows: today or this week when `date` is null, otherwise the day of `date` or the week
 * it belongs to.
 */
export type WorkedTimeSelection = {
	period: WorkedTimePeriod;
	date: string | null;
};

/**
 * The answer for a past day or week: loading until it arrives, unsupported from a WorkTracker that
 * doesn't know the command.
 */
export type WorkedTimeHistory = WorkedTimeSummary | "loading" | "failed" | "unsupported";

export type WorkedTimeView = {
	title: string;
	value: string;
	color: string;
	progress: ProgressBar;
};

/**
 * The bar under the value. Up to the target it runs to the target; past it, it runs to the time worked,
 * with a mark where the target was, as the overview of the day in the application.
 */
export type ProgressBar = {
	/** How much of the bar is filled, 0 to 1. */
	filled: number;
	/** Where the target is, 0 to 1, once the work went past it. */
	target: number | null;
	color: string;
	overtimeColor: string;
};

/**
 * Switches between the day and the week of the same date. The week that has today in it is this week.
 */
export function togglePeriod(selection: WorkedTimeSelection, now: Date): WorkedTimeSelection {
	if (selection.period === "week") {
		return { period: "today", date: selection.date };
	}

	const isThisWeek = selection.date === null || startOfWeek(parseDateString(selection.date)).getTime() === startOfWeek(now).getTime();
	return { period: "week", date: isThisWeek ? null : selection.date };
}

/**
 * Moves by days or by weeks, negative ticks into the past. Stops at today and at the limit of the history.
 */
export function moveSelection(selection: WorkedTimeSelection, ticks: number, now: Date): WorkedTimeSelection {
	const today = startOfDay(now);
	const current = selection.date === null ? today : parseDateString(selection.date);
	const earliest = addDays(today, -HISTORY_DAYS);

	let target = addDays(current, ticks * (selection.period === "week" ? 7 : 1));
	if (target < earliest) {
		target = earliest;
	}

	const isCurrent = selection.period === "week"
		? startOfWeek(target).getTime() >= startOfWeek(today).getTime()
		: target.getTime() >= today.getTime();

	return { period: selection.period, date: isCurrent ? null : toDateString(target) };
}

export function getHistoryKey(selection: WorkedTimeSelection): string | null {
	return selection.date === null ? null : `${selection.period}:${selection.date}`;
}

/**
 * What the worked time dial shows on its part of the touch strip: the time worked in the period against
 * its target, and a bar that turns green once the target is reached. A past period is dimmed.
 */
export function getWorkedTimeView(state: RemoteState | Disconnection, selection: WorkedTimeSelection, now: Date, history?: WorkedTimeHistory): WorkedTimeView {
	if (typeof state === "string") {
		const { text, color } = getDisconnectionText(state);
		return { title: "WorkTracker", value: text, color, progress: EMPTY_BAR };
	}

	if (selection.date !== null) {
		return getHistoryView(getHistoryTitle(selection.period, parseDateString(selection.date), now), history);
	}

	const isToday = selection.period === "today";
	const title = isToday ? "Today" : "This week";
	const time = state.workedTime;

	// A WorkTracker from before worked time
	if (time === null) {
		return { title, value: "—", color: OFFLINE_COLOR, progress: EMPTY_BAR };
	}

	const sinceReceived = time.running ? Math.max(0, (now.getTime() - state.receivedAt) / 1000) : 0;
	const worked = (isToday ? time.todaySeconds : time.weekSeconds) + sinceReceived;
	const target = isToday ? time.dailyTargetSeconds : time.weeklyTargetSeconds;

	return { title, ...getProgressView(worked, target, time.running ? RUNNING_COLOR : IDLE_COLOR, false) };
}

function getHistoryView(title: string, history: WorkedTimeHistory | undefined): WorkedTimeView {
	const empty = { title, color: EARLIER_COLOR, progress: EMPTY_BAR };

	if (history === undefined || history === "loading") {
		return { ...empty, value: "…" };
	}

	if (history === "failed") {
		return { ...empty, value: "Failed" };
	}

	if (history === "unsupported") {
		return { ...empty, value: "—" };
	}

	return { title, ...getProgressView(history.seconds, history.targetSeconds, EARLIER_COLOR, true) };
}

const EMPTY_BAR: ProgressBar = { filled: 0, target: null, color: PALETTE.muted, overtimeColor: PALETTE.muted };

/**
 * A past period keeps the shape of its bar, dimmed.
 */
function getProgressView(worked: number, target: number, color: string, isPast: boolean): Omit<WorkedTimeView, "title"> {
	const value = `${formatHoursMinutes(worked)} / ${formatHoursMinutes(target)}`;
	const dimmed = (fill: string) => isPast ? PALETTE.muted : fill;

	if (target <= 0) {
		return { value, color, progress: EMPTY_BAR };
	}

	if (worked < target) {
		return { value, color, progress: { filled: worked / target, target: null, color: dimmed(PALETTE.accentFill), overtimeColor: dimmed(PALETTE.overtime) } };
	}

	return { value, color, progress: { filled: 1, target: target / worked, color: dimmed(PALETTE.running), overtimeColor: dimmed(PALETTE.overtime) } };
}

/**
 * As a data URI for the pixmap of the layout: the track, the fill, and past the target the overtime and
 * the mark of the target across the whole height.
 */
export function renderProgressBar(bar: ProgressBar): string {
	const top = (BAR_HEIGHT - TRACK_HEIGHT) / 2;
	const radius = TRACK_HEIGHT / 2;
	const width = (fraction: number) => (fraction * BAR_WIDTH).toFixed(1);
	const parts = [`<rect width="${BAR_WIDTH}" height="${TRACK_HEIGHT}" fill="${PALETTE.track}"/>`];

	if (bar.target === null) {
		parts.push(`<rect width="${width(bar.filled)}" height="${TRACK_HEIGHT}" fill="${bar.color}"/>`);
	} else {
		parts.push(`<rect width="${width(bar.target)}" height="${TRACK_HEIGHT}" fill="${bar.color}"/>`);
		parts.push(`<rect x="${width(bar.target)}" width="${width(1 - bar.target)}" height="${TRACK_HEIGHT}" fill="${bar.overtimeColor}"/>`);
	}

	const track = `<clipPath id="track"><rect width="${BAR_WIDTH}" height="${TRACK_HEIGHT}" rx="${radius}"/></clipPath>`
		+ `<g transform="translate(0 ${top})" clip-path="url(#track)">${parts.join("")}</g>`;
	const mark = bar.target === null
		? ""
		: `<rect x="${(bar.target * BAR_WIDTH - 1).toFixed(1)}" width="2" height="${BAR_HEIGHT}" rx="1" fill="${PALETTE.targetMark}"/>`;

	const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${BAR_WIDTH}" height="${BAR_HEIGHT}" viewBox="0 0 ${BAR_WIDTH} ${BAR_HEIGHT}">${track}${mark}</svg>`;
	return `data:image/svg+xml;base64,${Buffer.from(svg, "utf8").toString("base64")}`;
}

/**
 * `Yesterday`, `Mon Nov 16`, `Last week`, `Week of Nov 2`.
 */
function getHistoryTitle(period: WorkedTimePeriod, date: Date, now: Date): string {
	if (period === "week") {
		const weekStart = startOfWeek(date);
		return getCalendarDaysBetween(weekStart, startOfWeek(now)) === 7 ? "Last week" : `Week of ${formatMonthDay(weekStart)}`;
	}

	return getCalendarDaysBetween(date, now) === 1 ? "Yesterday" : `${WEEKDAYS[date.getDay()]} ${formatMonthDay(date)}`;
}

/**
 * Whole minutes, so that the value changes once a minute and not on every render.
 */
export function formatHoursMinutes(seconds: number): string {
	const minutes = Math.floor(Math.max(0, seconds) / 60);
	return `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, "0")}`;
}
