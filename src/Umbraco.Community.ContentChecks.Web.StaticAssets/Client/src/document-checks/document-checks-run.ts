import type { EvaluationItemResponseModel, EvaluationRunResponseModel } from "../api/types.gen.js";

/** The part of a SignalR connection the run needs; the real `HubConnection` fits it. */
export interface RunHub {
    on(event: string, handler: (...args: never[]) => void): void;
    start(): Promise<void>;
    invoke(method: string, ...args: unknown[]): Promise<unknown>;
    stop(): Promise<void>;
    /** Called when the connection is gone for good (it won't reconnect). */
    onclose(handler: () => void): void;
    /** Called after an automatic reconnect, which has lost the run's group. */
    onreconnected(handler: () => void): void;
}

/** Everything the run needs from the outside world, so the run itself can be tested without a server. */
export interface RunDeps {
    /** Starts a run for the document and returns its id, or undefined when it couldn't start. */
    startRun(contentKey: string): Promise<string | undefined>;
    /** Builds the run hub connection, or returns undefined when it can't be built (e.g. no sign-in). */
    createHub(): Promise<RunHub | undefined>;
    /**
     * Reads the run's current state over plain HTTP, or undefined when it couldn't be read. When given,
     * a hub that can't connect or drops for good falls back to polling this until the run completes.
     */
    getRun?(runId: string): Promise<EvaluationRunResponseModel | undefined>;
    /** How long to wait between polls. Defaults to {@link POLL_INTERVAL_MS}. */
    pollIntervalMs?: number;
}

export const POLL_INTERVAL_MS = 3000;
/** Polls in a row that may fail before the run is given up on. */
const MAX_POLL_FAILURES = 5;

export interface RunProgress {
    done: number;
    total: number;
}

export interface RunCallbacks {
    onProgress(progress: RunProgress): void;
    /** A message for the error toast. */
    onError(message: string): void;
    /** "finished": the run changed what's stored, so read the summary again. "failed": it didn't. */
    onSettled(outcome: "finished" | "failed"): void;
}

/**
 * Starts a run and watches it over the backoffice's own SignalR hub, joining the run's group so the
 * server pushes progress as it happens, with no polling while it's connected. If the hub can't connect
 * or drops for good, it falls back to polling the run over HTTP. `JoinRun` also replays whatever's already
 * known about the run as soon as it's joined, so a client that connects after some (or all) items
 * have already finished still sees their state.
 */
export class CcCheckRun {
    #deps: RunDeps;
    #callbacks: RunCallbacks;
    #hub?: RunHub;
    #stopped = false;
    #polling = false;
    #pollTimer?: ReturnType<typeof setTimeout>;
    /** Item errors already reported, so a replay of an item doesn't toast it twice. */
    #reported = new Set<string>();
    /** The furthest progress shown so far, as a fraction; starts below 0 so the first "0 of N" shows. */
    #furthest = -1;

    constructor(deps: RunDeps, callbacks: RunCallbacks) {
        this.#deps = deps;
        this.#callbacks = callbacks;
    }

    async start(contentKey: string) {
        const runId = await this.#deps.startRun(contentKey);
        if (this.#stopped) return;
        if (!runId) return this.#settle("failed", "Could not start the run.");

        const hub = await this.#deps.createHub();
        if (this.#stopped) {
            // Stopped while the connection was being built: nothing else holds it, so close it here.
            await hub?.stop();
            return;
        }
        if (!hub) return this.#settle("failed", "Could not watch the run.");
        this.#hub = hub;

        hub.on("progress", (item: EvaluationItemResponseModel) => this.#onItem(item));
        hub.on("complete", (run: EvaluationRunResponseModel) => {
            run.items.forEach((item) => this.#onItem(item));
            this.#settle("finished");
        });

        // A reconnect starts a new connection that is in no group, so join again; the server replays.
        hub.onreconnected(() => {
            hub.invoke("JoinRun", runId).catch(() => this.#fallBack(runId, "Lost the connection to the run."));
        });
        hub.onclose(() => this.#fallBack(runId, "Lost the connection to the run."));

        try {
            await hub.start();
            if (this.#stopped) return;
            await hub.invoke("JoinRun", runId);
        } catch {
            // The hub connection itself failed (e.g. a proxy blocking the WebSocket upgrade).
            this.#fallBack(runId, "Could not watch the run.");
        }
    }

    /** The hub is no use: poll the run over HTTP if we can, otherwise give up with `error`. */
    #fallBack(runId: string, error: string) {
        if (this.#stopped || this.#polling) return;
        if (!this.#deps.getRun) return this.#settle("failed", error);
        this.#polling = true;
        void this.#hub?.stop();
        this.#hub = undefined;
        this.#poll(runId, 0);
    }

    #poll(runId: string, failures: number) {
        this.#pollTimer = setTimeout(async () => {
            let run: EvaluationRunResponseModel | undefined;
            try {
                run = await this.#deps.getRun!(runId);
            } catch {
                // A rejected read counts as a failed poll.
            }
            if (this.#stopped) return;
            if (!run) {
                if (failures + 1 >= MAX_POLL_FAILURES) return this.#settle("failed", "Lost the connection to the run.");
                return this.#poll(runId, failures + 1);
            }
            run.items.forEach((item) => this.#onItem(item));
            if (run.status === "Completed") return this.#settle("finished");
            this.#poll(runId, 0);
        }, this.#deps.pollIntervalMs ?? POLL_INTERVAL_MS);
    }

    /** Stops watching (the run itself carries on on the server) without reporting an outcome. */
    stop() {
        this.#stopped = true;
        clearTimeout(this.#pollTimer);
        void this.#hub?.stop();
        this.#hub = undefined;
    }

    #onItem(item: EvaluationItemResponseModel) {
        if (this.#stopped) return;
        if (item.error) {
            const id = `${item.contentKey}:${item.error}`;
            if (!this.#reported.has(id)) {
                this.#reported.add(id);
                this.#callbacks.onError(item.error);
            }
            return;
        }
        if (item.progress) {
            const done = Number(item.progress.targetsCompleted);
            const total = Number(item.progress.targetsTotal);
            if (total <= 0) return;
            const fraction = done / total;
            // A replayed or out-of-order update must not pull the bar back.
            if (fraction <= this.#furthest) return;
            this.#furthest = fraction;
            this.#callbacks.onProgress({ done, total });
        }
    }

    #settle(outcome: "finished" | "failed", error?: string) {
        if (this.#stopped) return;
        if (error) this.#callbacks.onError(error);
        this.stop();
        this.#callbacks.onSettled(outcome);
    }
}
