import type { Disconnection } from "./client";
import { formatMonthDay, getCalendarDaysBetween, WEEKDAYS } from "./dates.ts";
import { getDisconnectionText } from "./disconnection.ts";
import { PALETTE } from "./palette.ts";
import type { RemoteState, ScheduledWork, WorkItem } from "./protocol";

const TRACKING_COLOR = PALETTE.running;
const SCHEDULED_COLOR = PALETTE.accentText;
const IDLE_COLOR = PALETTE.text;
const EARLIER_COLOR = PALETTE.muted;

const DAYS_SHOWN_AS_WEEKDAY = 6;

const MILLISECONDS_PER_MINUTE = 60000;

export type WorkDialView = {
	title: string;
	value: string;
	color: string;
};

/**
 * What the work dial shows on its part of the touch strip. While the start is being corrected, active
 * work shows where it starts instead of how long it runs.
 */
export function getWorkDialView(state: RemoteState | Disconnection, now: Date, startShiftMinutes: number = 0, showStart: boolean = false): WorkDialView {
	if (typeof state === "string") {
		const { text, color } = getDisconnectionText(state);
		return { title: "WorkTracker", value: text, color };
	}

	if (state.activeWork !== null) {
		const shiftMilliseconds = startShiftMinutes * MILLISECONDS_PER_MINUTE;
		return {
			title: getWorkLabel(state.activeWork),
			value: showStart
				? `from ${formatTimeOfDay(Date.parse(state.activeWork.startedAt) + shiftMilliseconds)}`
				: formatElapsed(getElapsedMilliseconds(state.activeWork, now) - shiftMilliseconds),
			color: TRACKING_COLOR
		};
	}

	// WorkTracker sends a new state when the scheduled work ends, this only covers the moment until then
	if (state.scheduledWork && Date.parse(state.scheduledWork.endTime) > now.getTime()) {
		return {
			title: getWorkLabel(state.scheduledWork),
			value: formatTimeRange(state.scheduledWork),
			color: SCHEDULED_COLOR
		};
	}

	if (state.lastWork !== null) {
		return { title: getWorkLabel(state.lastWork), ...getLastWorkValue(state.lastWork, now) };
	}

	return { title: "WorkTracker", value: "No work", color: IDLE_COLOR };
}

/**
 * How many whole minutes the start of the work can move later without ending up in the future.
 */
export function getLatestStartShiftMinutes(work: WorkItem, now: Date): number {
	return Math.max(0, Math.floor(getElapsedMilliseconds(work, now) / MILLISECONDS_PER_MINUTE));
}

/**
 * Work from an earlier day says when it ended, dimmed, so that it isn't taken for today's: the weekday
 * within the last week, the date before that, when the same weekday would mean two different days.
 */
function getLastWorkValue(work: WorkItem, now: Date): Pick<WorkDialView, "value" | "color"> {
	if (!work.endedAt) {
		return { value: "Stopped", color: IDLE_COLOR };
	}

	const ended = new Date(work.endedAt);
	const daysAgo = getCalendarDaysBetween(ended, now);
	if (daysAgo <= 0) {
		return { value: "Stopped", color: IDLE_COLOR };
	}

	return {
		value: daysAgo <= DAYS_SHOWN_AS_WEEKDAY
			? `${WEEKDAYS[ended.getDay()]} ${formatTimeOfDay(work.endedAt)}`
			: formatMonthDay(ended),
		color: EARLIER_COLOR
	};
}

function getElapsedMilliseconds(work: WorkItem, now: Date): number {
	return now.getTime() - Date.parse(work.startedAt);
}

function getWorkLabel(work: Pick<WorkItem, "ticketId" | "description">): string {
	return work.ticketId || work.description || "";
}

function formatTimeRange(work: ScheduledWork): string {
	return `${formatTimeOfDay(work.startTime)}–${formatTimeOfDay(work.endTime)}`;
}

function formatTimeOfDay(time: string | number): string {
	const date = new Date(time);
	return [date.getHours(), date.getMinutes()].map((part) => String(part).padStart(2, "0")).join(":");
}

/**
 * The same format as the application. Clamped at zero: stored start times are rounded to the minute,
 * so work started a moment ago can have its start slightly ahead of the clock.
 */
export function formatElapsed(milliseconds: number): string {
	const totalSeconds = Math.max(0, Math.floor(milliseconds / 1000));
	const hours = Math.floor(totalSeconds / 3600);
	const minutes = Math.floor((totalSeconds % 3600) / 60);
	const seconds = totalSeconds % 60;

	return [hours, minutes, seconds].map((part) => String(part).padStart(2, "0")).join(":");
}
