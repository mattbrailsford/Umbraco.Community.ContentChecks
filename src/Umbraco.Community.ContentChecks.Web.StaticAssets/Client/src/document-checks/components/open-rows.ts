/**
 * Keys of the merged rows the editor has opened. Lives outside the row element because the view
 * redraws its rows when it reloads after Check again, and an open row should stay open.
 */
const openKeys = new Set<string>();

export const isRowOpen = (key: string) => openKeys.has(key);

export const setRowOpen = (key: string, open: boolean) => {
    if (open) openKeys.add(key);
    else openKeys.delete(key);
};
