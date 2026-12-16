/**
 * Whether a rendered block label is something an editor can use as the block's name. A label
 * template can resolve to nothing useful: only its prefix ("Image:"), a whole-label placeholder in
 * brackets ("[No heading]", "[HIDDEN]"), or raw expression text the renderer couldn't evaluate
 * ("heading != '' ? heading : ..."). Those never reach the row text, the where or the places.
 * Brackets inside a real label ("Pricing [2026]") are kept.
 */
export function isUsableBlockLabel(text: string): boolean {
    const trimmed = text.trim();
    if (trimmed.length === 0) return false;
    if (trimmed.endsWith(":")) return false;
    if (/^\[[^\]]*\]$/.test(trimmed)) return false;
    if (/^[^:]{1,40}:\s*\[[^\]]*\]$/.test(trimmed)) return false;
    if (/[=!]=|\$\w+\.| \? .* : /.test(trimmed)) return false;
    return true;
}
