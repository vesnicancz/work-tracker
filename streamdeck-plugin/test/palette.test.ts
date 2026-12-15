import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { describe, it } from "node:test";

import { PALETTE } from "../src/palette.ts";

const colorsOf = (layout: string) => JSON.parse(readFileSync(new URL(`../com.vesnicancz.worktracker.sdPlugin/layouts/${layout}.json`, import.meta.url), "utf8"))
	.items.filter((item) => item.color).map((item) => [item.key, item.color]);

describe("the layouts", () => {
	it("start with the colors of the palette: the label secondary, the value dimmed until the state arrives", () => {
		for (const layout of ["work", "worked-time"]) {
			assert.deepEqual(colorsOf(layout), [["label", PALETTE.secondaryText], ["value", PALETTE.muted]], layout);
		}
	});
});
