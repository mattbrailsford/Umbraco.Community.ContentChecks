import { expect } from "@open-wc/testing";

/**
 * Asserts a lookup found nothing. `expect(el).to.equal(null)` hangs the test run when it fails,
 * because chai tries to print the element it found; comparing first keeps the failure quick.
 */
export function expectNone(found: unknown): void {
    expect(found === null || found === undefined, "expected nothing, but found something").to.equal(true);
}
