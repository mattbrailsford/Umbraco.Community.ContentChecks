/** A button's accessible name: a `uui-button`'s label, or the text of a plain button. */
function nameOf(button: Element): string {
    return (button.getAttribute("label") ?? button.textContent ?? "").trim();
}

/** Every button (UUI or plain) directly in `root` whose name is `name`. Nested shadow roots aren't searched. */
export function findButtons(root: ParentNode, name: string): Element[] {
    return Array.from(root.querySelectorAll("uui-button, button")).filter((button) => nameOf(button) === name);
}

/** The first button in `root` named `name`, or null. */
export function findButton(root: ParentNode, name: string): Element | null {
    return findButtons(root, name)[0] ?? null;
}
