import { css, customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";

/** Widths (percent) of the two bars of each row, one entry per group. */
const GROUPS = [
    {
        heading: "Must fix",
        rows: [
            [62, 34],
            [48, 26],
        ],
    },
    { heading: "Suggestions", rows: [[70, 40]] },
];

/**
 * A faded stand-in for the Must fix and Suggestions lists, drawn under the status card when there
 * are no results yet, so the editor sees what the page will fill with. Purely decorative: hidden
 * from assistive tech and not clickable.
 */
@customElement("cc-checks-ghost")
export class CcChecksGhostElement extends UmbLitElement {
    @property({ reflect: true, attribute: "aria-hidden" })
    ariaHidden = "true";

    override render() {
        return html`${GROUPS.map(
            (group) => html`
                <uui-box>
                    <div slot="headline"><span class="dot"></span>${group.heading}</div>
                    ${group.rows.map(
                        ([title, detail]) => html`
                            <div class="row">
                                <div class="bar title" style="width:${title}%"></div>
                                <div class="bar" style="width:${detail}%"></div>
                            </div>
                        `,
                    )}
                </uui-box>
            `,
        )}`;
    }

    static override styles = css`
        :host {
            display: flex;
            flex-direction: column;
            gap: var(--uui-size-layout-1);
            pointer-events: none;
            user-select: none;
            cursor: default;
        }
        uui-box {
            --uui-box-default-padding: 0;
        }
        [slot="headline"] {
            opacity: 0.45;
        }
        .dot {
            display: inline-block;
            width: 10px;
            height: 10px;
            border-radius: 50%;
            margin-right: var(--uui-size-space-3);
            background: var(--uui-color-border);
        }
        .row {
            padding: var(--uui-size-space-4) var(--uui-size-space-5);
        }
        .row + .row {
            border-top: 1px solid var(--uui-color-divider);
        }
        .bar {
            height: 10px;
            border-radius: 999px;
            background: var(--uui-color-border);
            opacity: 0.55;
        }
        .bar.title {
            height: 12px;
        }
        .bar + .bar {
            margin-top: var(--uui-size-space-3);
        }
    `;
}

export default CcChecksGhostElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-checks-ghost": CcChecksGhostElement;
    }
}
