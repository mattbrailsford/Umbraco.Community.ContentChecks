import { randomUUID } from "node:crypto";
import { expect, test as base } from "@playwright/test";
import {
    AliasHelper,
    ApiHelpers,
    BlockListDataTypeBuilder,
    DocumentBuilder,
    DocumentTypeBuilder,
} from "@umbraco-cms/acceptance-test-helpers";

const POLICIES_URL = "/umbraco/content-checks/management/api/v1/policies";

/** A document the spec owns, built to give known check results. */
export interface ChecksContent {
    documentId: string;
    documentName: string;
}

type PolicyCheck = {
    name: string;
    propertyAlias: string;
    level: "Mandatory" | "Recommended";
};

// Required-property checks are the only check type used: they need no AI keys and fail on an empty field.
async function createPolicy(
    api: ApiHelpers,
    name: string,
    contentTypeKey: string,
    checks: PolicyCheck[],
): Promise<string> {
    const key = randomUUID();
    // The helpers' post carries the logged-in session's credentials.
    const response = await api.post(`${api.baseUrl}${POLICIES_URL}`, {
        key,
        alias: AliasHelper.toAlias(name),
        name,
        contentTypeKey,
        checks: checks.map((c) => ({
            checkTypeAlias: "required-property",
            name: c.name,
            config: { propertyAlias: c.propertyAlias },
            requirementLevel: c.level,
        })),
    });
    expect(response.ok(), `Creating policy ${name} returned ${response.status()}`).toBeTruthy();
    return key;
}

async function deletePolicy(api: ApiHelpers, key: string): Promise<void> {
    const response = await api.delete(`${api.baseUrl}${POLICIES_URL}/${key}`);
    expect(response.ok(), `Deleting policy ${key} returned ${response.status()}`).toBeTruthy();
}

async function build(api: ApiHelpers, undo: Array<() => Promise<unknown>>): Promise<ChecksContent> {
    const unique = `${Date.now().toString(36)}${randomUUID().slice(0, 4)}`;
    const names = {
        element: `CC E2E block ${unique}`,
        blockList: `CC E2E blocks ${unique}`,
        docType: `CC E2E page ${unique}`,
        policyDoc: `CC E2E page policy ${unique}`,
        policyBlock: `CC E2E block policy ${unique}`,
        document: `CC E2E document ${unique}`,
    };

    const textstring = await api.dataType.getByName("Textstring");
    expect(textstring, "The Textstring data type should exist").toBeTruthy();

    // A block with one text field, which the block policy requires.
    const elementGroup = randomUUID();
    const elementId = await api.documentType.create(
        new DocumentTypeBuilder()
            .withName(names.element)
            .withAlias(AliasHelper.toAlias(names.element))
            .withIsElement(true)
            .addContainer()
            .withName("Content")
            .withId(elementGroup)
            .withType("Group")
            .done()
            .addProperty()
            .withContainerId(elementGroup)
            .withAlias("heading")
            .withName("Heading")
            .withDataTypeId(textstring.id)
            .done()
            .build(),
    );
    undo.push(() => api.documentType.delete(elementId));

    const blockListId = await api.dataType.save(
        new BlockListDataTypeBuilder()
            .withName(names.blockList)
            .addBlock()
            .withContentElementTypeKey(elementId)
            .done()
            .build(),
    );
    undo.push(() => api.dataType.delete(blockListId));

    // A page with two empty text fields (the policy requires them) and a block list.
    const pageGroup = randomUUID();
    const docTypeId = await api.documentType.create(
        new DocumentTypeBuilder()
            .withName(names.docType)
            .withAlias(AliasHelper.toAlias(names.docType))
            .withAllowedAsRoot(true)
            .addContainer()
            .withName("Content")
            .withId(pageGroup)
            .withType("Group")
            .done()
            .addProperty()
            .withContainerId(pageGroup)
            .withAlias("metaDescription")
            .withName("Meta description")
            .withDataTypeId(textstring.id)
            .withSortOrder(0)
            .done()
            .addProperty()
            .withContainerId(pageGroup)
            .withAlias("metaKeywords")
            .withName("Meta keywords")
            .withDataTypeId(textstring.id)
            .withSortOrder(1)
            .done()
            .addProperty()
            .withContainerId(pageGroup)
            .withAlias("blocks")
            .withName("Blocks")
            .withDataTypeId(blockListId)
            .withSortOrder(2)
            .done()
            .build(),
    );
    undo.push(() => api.documentType.delete(docTypeId));

    // Mandatory + Recommended on the page, and a Recommended check on the block. With two blocks,
    // the block check fails in two places, so its row can be opened.
    const pagePolicy = await createPolicy(api, names.policyDoc, docTypeId, [
        {
            name: "Meta description required",
            propertyAlias: "metaDescription",
            level: "Mandatory",
        },
        {
            name: "Meta keywords recommended",
            propertyAlias: "metaKeywords",
            level: "Recommended",
        },
    ]);
    undo.push(() => deletePolicy(api, pagePolicy));
    const blockPolicy = await createPolicy(api, names.policyBlock, elementId, [
        {
            name: "Block heading recommended",
            propertyAlias: "heading",
            level: "Recommended",
        },
    ]);
    undo.push(() => deletePolicy(api, blockPolicy));

    const blockKeys = [randomUUID(), randomUUID()];
    const blockList = new DocumentBuilder()
        .withDocumentTypeId(docTypeId)
        .addVariant()
        .withName(names.document)
        .done()
        .addValue()
        .withAlias("blocks")
        .addBlockListValue();
    for (const key of blockKeys) {
        // An empty value, not a missing one: a block without the property would be "not applicable".
        blockList
            .addContentData()
            .withContentTypeKey(elementId)
            .withKey(key)
            .addContentDataValue()
            .withAlias("heading")
            .withEditorAlias("Umbraco.TextBox")
            .withValue("")
            .done()
            .done();
        blockList.addExpose().withContentKey(key).done();
        blockList.addLayout().withContentKey(key).done();
    }
    const documentId = await api.document.create(blockList.done().done().build());
    undo.push(async () => {
        const status = await api.document.delete(documentId);
        expect(status, `Deleting document ${documentId} returned ${status}`).toBe(200);
    });

    return { documentId, documentName: names.document };
}

/**
 * A fixture that creates the content a spec needs and removes it afterwards, even when the
 * spec fails. Nothing relies on the demo site's seed.
 */
export const test = base.extend<{ checksContent: ChecksContent }>({
    checksContent: async ({ page }, use) => {
        const api = new ApiHelpers(page);
        const undo: Array<() => Promise<unknown>> = [];
        try {
            await use(await build(api, undo));
        } finally {
            // Newest first: the document and policies go before the types they use.
            for (const step of undo.reverse()) {
                await step().catch((error) => console.warn("E2E cleanup step failed:", error));
            }
        }
    },
});

export { expect } from "@playwright/test";
