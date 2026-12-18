import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import "@umbraco-cms/backoffice/components";
import "@umbraco-cms/backoffice/property";
import { localizationManifests } from "../../../localization/manifests.js";
import type { CheckConfigFieldResponseModel, CheckConfigSchemaResponseModel } from "../../../api/types.gen.js";
import "./model-editor.element.js";
import type { CcModelEditorElement, ContentChecksModelEditorChangeEventDetail } from "./model-editor.element.js";

const field = (overrides: Partial<CheckConfigFieldResponseModel>): CheckConfigFieldResponseModel => ({
    key: "k",
    label: "Label",
    sortOrder: 0,
    isRequired: false,
    ...overrides,
});

const toggleField = (key: string, label: string, description: string, group = "#ccFieldGroups_criteriaLabel") =>
    field({ key, label, description, group, editorUiAlias: "Umb.PropertyEditorUi.Toggle", defaultValue: true });

const schema: CheckConfigSchemaResponseModel = {
    fields: [
        toggleField("criteria.alt-present.enabled", "Has alt text", "Every image has alt text"),
        field({
            key: "criteria.alt-length.min",
            label: "Length minimum",
            group: "#ccFieldGroups_altTextQualityLabel",
            editorUiAlias: "Umb.PropertyEditorUi.Integer",
            defaultValue: 10,
        }),
    ],
};

async function render(
    model: Record<string, unknown> | undefined,
    changes: Array<Record<string, unknown>> = [],
    withSchema: CheckConfigSchemaResponseModel = schema,
) {
    // Like the modal that hosts it, the test hands each emitted model back to the editor.
    const element = await fixture<CcModelEditorElement>(
        html`<cc-model-editor
            .schema=${withSchema}
            .model=${model}
            @change=${(e: CustomEvent<ContentChecksModelEditorChangeEventDetail>) => {
                changes.push(e.detail.model);
                (e.target as CcModelEditorElement).model = e.detail.model;
            }}>
        </cc-model-editor>`,
    );
    await waitUntil(() => element.shadowRoot?.querySelector("umb-property"));
    return element;
}

const properties = (element: CcModelEditorElement) =>
    Array.from(element.shadowRoot!.querySelectorAll<HTMLElement>("umb-property"));

// The CMS's toggle editor isn't reachable through a public subpath, so the test loads it by the URL
// the runner serves it from (the runner's root is the repo root).
const toggleEditorUrl =
    "/node_modules/@umbraco-cms/backoffice/dist-cms/packages/property-editors/toggle/property-editor-ui-toggle.element.js";
const toggleEditorManifest = {
    type: "propertyEditorUi",
    alias: "Umb.PropertyEditorUi.Toggle",
    name: "Toggle Property Editor UI",
    element: () => import(/* @vite-ignore */ toggleEditorUrl),
    meta: { label: "Toggle", propertyEditorSchemaAlias: "Umbraco.TrueFalse", icon: "icon-checkbox", group: "common" },
};

const dropdownEditorUrl =
    "/node_modules/@umbraco-cms/backoffice/dist-cms/packages/property-editors/dropdown/property-editor-ui-dropdown.element.js";
const dropdownEditorManifest = {
    type: "propertyEditorUi",
    alias: "Umb.PropertyEditorUi.Dropdown",
    name: "Dropdown Property Editor UI",
    element: () => import(/* @vite-ignore */ dropdownEditorUrl),
    meta: {
        label: "Dropdown",
        propertyEditorSchemaAlias: "Umbraco.DropDown.Flexible",
        icon: "icon-list",
        group: "lists",
    },
};

// A criterion's setting that shows only while its "On" toggle is on.
const toggleLinkedSchema: CheckConfigSchemaResponseModel = {
    fields: [
        toggleField("criteria.alt-length.enabled", "Length", "Alt text is a sensible length"),
        field({
            key: "criteria.alt-length.min",
            label: "Minimum length",
            group: "#ccFieldGroups_criteriaLabel",
            sortOrder: 1,
            editorUiAlias: "Umb.PropertyEditorUi.Integer",
            defaultValue: 10,
            visibleWhen: { key: "criteria.alt-length.enabled", values: [true] },
        }),
    ],
};

// A setting that shows only while a dropdown holds one of two options.
const dropdownLinkedSchema: CheckConfigSchemaResponseModel = {
    fields: [
        field({
            key: "mode",
            label: "Mode",
            editorUiAlias: "Umb.PropertyEditorUi.Dropdown",
            editorConfig: { items: ["basic", "advanced", "expert"] },
            defaultValue: ["basic"],
        }),
        field({
            key: "depth",
            label: "Depth",
            sortOrder: 1,
            editorUiAlias: "Umb.PropertyEditorUi.Integer",
            defaultValue: 3,
            visibleWhen: { key: "mode", values: ["advanced", "expert"] },
        }),
    ],
};

const aliases = (element: CcModelEditorElement) => properties(element).map((p) => p.getAttribute("alias"));

async function clickToggle(row: HTMLElement) {
    await waitUntil(() => row.shadowRoot?.querySelector("umb-property-editor-ui-toggle"));
    const editor = row.shadowRoot!.querySelector("umb-property-editor-ui-toggle")!;
    await waitUntil(() =>
        editor.shadowRoot?.querySelector("umb-input-toggle")?.shadowRoot?.querySelector("uui-toggle"),
    );
    editor.shadowRoot!.querySelector("umb-input-toggle")!.shadowRoot!.querySelector("uui-toggle")!.click();
}

describe("cc-model-editor", () => {
    before(async () => {
        umbExtensionsRegistry.registerMany([
            toggleEditorManifest,
            dropdownEditorManifest,
            ...localizationManifests,
        ] as Array<UmbExtensionManifest>);
        await umbLocalizationRegistry.loadLanguage("en");
    });

    describe("happy path", () => {
        // AC5. Given any criterion in the modal
        describe("given a criterion's On field", () => {
            // When it renders
            it("its first row is a toggle labelled with the criterion's name and its one-line description", async () => {
                const element = await render({});
                const row = properties(element)[0] as HTMLElement & { label: string; description: string };

                expect([row.getAttribute("label"), row.getAttribute("description")]).to.deep.equal([
                    "Has alt text",
                    "Every image has alt text",
                ]);
                await waitUntil(() => row.shadowRoot?.querySelector("umb-property-editor-ui-toggle"));
            });

            it("the toggle shows no text of its own", async () => {
                const element = await render({});
                const row = properties(element)[0];
                await waitUntil(() => row.shadowRoot?.querySelector("umb-property-editor-ui-toggle"));
                const editor = row.shadowRoot!.querySelector("umb-property-editor-ui-toggle")!;
                await waitUntil(() => editor.shadowRoot?.querySelector("umb-input-toggle")?.shadowRoot);
                const inputToggle = editor.shadowRoot!.querySelector("umb-input-toggle")!;
                const uuiToggle = inputToggle.shadowRoot!.querySelector("uui-toggle");

                expect(uuiToggle, "the toggle control").to.not.equal(null);
                expect(uuiToggle!.textContent!.trim()).to.equal("");
                expect(uuiToggle!.shadowRoot!.textContent!.trim()).to.equal("");
            });
        });

        describe("given dotted field keys", () => {
            it("emits the defaults as nested objects", async () => {
                const changes: Array<Record<string, unknown>> = [];
                await render({}, changes);
                await waitUntil(() => changes.length > 0);

                expect(changes[0]).to.deep.equal({
                    criteria: { "alt-present": { enabled: true }, "alt-length": { min: 10 } },
                });
            });

            it("reads each value from the nested model, so a full model emits nothing", async () => {
                const changes: Array<Record<string, unknown>> = [];
                const element = await render(
                    { criteria: { "alt-present": { enabled: true }, "alt-length": { min: 20 } } },
                    changes,
                );
                await element.updateComplete;
                await element.updateComplete;

                expect(changes).to.deep.equal([]);
            });

            it("emits the nested model when an editor's value changes", async () => {
                const changes: Array<Record<string, unknown>> = [];
                const element = await render(
                    { criteria: { "alt-present": { enabled: true }, "alt-length": { min: 20 } } },
                    changes,
                );
                const row = properties(element)[0];
                await waitUntil(() => row.shadowRoot?.querySelector("umb-property-editor-ui-toggle"));
                const editor = row.shadowRoot!.querySelector("umb-property-editor-ui-toggle")!;
                await waitUntil(() =>
                    editor.shadowRoot?.querySelector("umb-input-toggle")?.shadowRoot?.querySelector("uui-toggle"),
                );
                const toggle = editor
                    .shadowRoot!.querySelector("umb-input-toggle")!
                    .shadowRoot!.querySelector("uui-toggle")!;

                toggle.click();
                await waitUntil(() => changes.length > 0);

                expect(changes.at(-1)).to.deep.equal({
                    criteria: { "alt-present": { enabled: false }, "alt-length": { min: 20 } },
                });
            });

            it("gives each property a dot-free alias", async () => {
                const element = await render({});

                expect(properties(element).map((p) => p.getAttribute("alias"))).to.deep.equal([
                    "criteria__alt-present__enabled",
                    "criteria__alt-length__min",
                ]);
            });

            it("shows group headings as translated text", async () => {
                const element = await render({});
                const headings = Array.from(element.shadowRoot!.querySelectorAll("uui-box")).map((b) =>
                    b.getAttribute("headline"),
                );

                expect(headings).to.deep.equal(["Criteria", "Alt text quality"]);
            });
        });
    });

    describe("conditional visibility", () => {
        describe("given a field linked to a toggle", () => {
            it("shows the field while the toggle is on, lined up with the other fields", async () => {
                const element = await render({}, [], toggleLinkedSchema);
                await waitUntil(() => properties(element).length === 2);

                expect(aliases(element)).to.deep.equal(["criteria__alt-length__enabled", "criteria__alt-length__min"]);
                expect(properties(element)[1].parentElement!.tagName).to.equal("UUI-BOX");
            });

            it("hides the field while the toggle is off", async () => {
                const element = await render(
                    { criteria: { "alt-length": { enabled: false, min: 10 } } },
                    [],
                    toggleLinkedSchema,
                );

                expect(aliases(element)).to.deep.equal(["criteria__alt-length__enabled"]);
            });

            it("hides and shows the field live as the toggle changes, keeping its stored value", async () => {
                const changes: Array<Record<string, unknown>> = [];
                const element = await render(
                    { criteria: { "alt-length": { enabled: true, min: 25 } } },
                    changes,
                    toggleLinkedSchema,
                );
                await waitUntil(() => properties(element).length === 2);

                await clickToggle(properties(element)[0]);
                await waitUntil(() => properties(element).length === 1);
                expect(changes.at(-1)).to.deep.equal({ criteria: { "alt-length": { enabled: false, min: 25 } } });

                await clickToggle(properties(element)[0]);
                await waitUntil(() => properties(element).length === 2);
                expect(changes.at(-1)).to.deep.equal({ criteria: { "alt-length": { enabled: true, min: 25 } } });
            });
        });

        describe("given a field below a linked field", () => {
            it("keeps that field's element when the linked field appears", async () => {
                const schemaWithTail: CheckConfigSchemaResponseModel = {
                    fields: [
                        ...toggleLinkedSchema.fields,
                        toggleField("criteria.alt-length.exclude", "Not a file name", "Alt text isn't a file name"),
                    ].map((f, i) => ({ ...f, sortOrder: i })),
                };
                const element = await render(
                    { criteria: { "alt-length": { enabled: false, min: 10, exclude: true } } },
                    [],
                    schemaWithTail,
                );
                await waitUntil(() => properties(element).length === 2);
                const before = properties(element)[1];
                expect(before.getAttribute("alias")).to.equal("criteria__alt-length__exclude");

                await clickToggle(properties(element)[0]);
                await waitUntil(() => properties(element).length === 3);

                expect(properties(element)[2]).to.equal(before);
            });
        });

        describe("given a field linked to a dropdown", () => {
            it("hides the field when the dropdown holds another option", async () => {
                const element = await render({ mode: ["basic"], depth: 3 }, [], dropdownLinkedSchema);

                expect(aliases(element)).to.deep.equal(["mode"]);
            });

            it("shows the field when the dropdown holds one of the listed options", async () => {
                const element = await render({ mode: ["expert"], depth: 3 }, [], dropdownLinkedSchema);

                expect(aliases(element)).to.deep.equal(["mode", "depth"]);
            });

            it("follows the dropdown live", async () => {
                const changes: Array<Record<string, unknown>> = [];
                const element = await render({ mode: ["basic"], depth: 7 }, changes, dropdownLinkedSchema);
                const row = properties(element)[0];
                await waitUntil(() => row.shadowRoot?.querySelector("umb-property-editor-ui-dropdown"));
                const editor = row.shadowRoot!.querySelector("umb-property-editor-ui-dropdown") as HTMLElement & {
                    value: string[];
                };

                editor.value = ["advanced"];
                editor.dispatchEvent(new Event("change", { bubbles: true }));
                await waitUntil(() => properties(element).length === 2);
                expect(changes.at(-1)).to.deep.equal({ mode: ["advanced"], depth: 7 });

                editor.value = ["basic"];
                editor.dispatchEvent(new Event("change", { bubbles: true }));
                await waitUntil(() => properties(element).length === 1);
                expect(changes.at(-1)).to.deep.equal({ mode: ["basic"], depth: 7 });
            });
        });

        describe("given a field with no condition", () => {
            it("always shows it", async () => {
                const element = await render({});

                expect(aliases(element)).to.deep.equal(["criteria__alt-present__enabled", "criteria__alt-length__min"]);
            });
        });
    });
});
