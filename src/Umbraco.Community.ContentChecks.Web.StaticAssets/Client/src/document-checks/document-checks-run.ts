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
}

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
 * server pushes progress as it happens -- no polling. `JoinRun` also replays whatever's already
 * known about the run as soon as it's joined, so a client that connects after some (or all) items
 * have already finished still sees their state.
 */
export class CcCheckRun {
    #deps: RunDeps;
    #callbacks: RunCallbacks;
    #hub?: RunHub;
    #stopped = false;
    /** Item errors already reported, so a replay of an item doesn't toast it twice. */
    #reported = new Set<string>();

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
            hub.invoke("JoinRun", runId).catch(() => this.#settle("failed", "Lost the connection to the run."));
        });
        hub.onclose(() => this.#settle("failed", "Lost the connection to the run."));

        try {
            await hub.start();
            if (this.#stopped) return;
            await hub.invoke("JoinRun", runId);
        } catch {
            // The hub connection itself failed (e.g. a proxy blocking the WebSocket upgrade).
            this.#settle("failed", "Could not watch the run.");
        }
    }

    /** Stops watching (the run itself carries on on the server) without reporting an outcome. */
    stop() {
        this.#stopped = true;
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
            this.#callbacks.onProgress({
                done: Number(item.progress.targetsCompleted),
                total: Number(item.progress.targetsTotal),
            });
        }
    }

    #settle(outcome: "finished" | "failed", error?: string) {
        if (this.#stopped) return;
        if (error) this.#callbacks.onError(error);
        this.stop();
        this.#callbacks.onSettled(outcome);
    }
}
