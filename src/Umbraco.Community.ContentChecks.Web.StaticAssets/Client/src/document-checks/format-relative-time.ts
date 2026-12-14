const RELATIVE_TIME_FORMATTER = new Intl.RelativeTimeFormat(undefined, { numeric: "auto" });

/**
 * "2 minutes ago", "yesterday": how long before `now` an ISO timestamp was. A timestamp ahead of
 * `now` (the server's clock a little ahead of the browser's) reads as "now", never as the future.
 */
export function formatRelativeTime(iso: string, now: number) {
    const diffSeconds = Math.min(0, Math.round((new Date(iso).getTime() - now) / 1000));
    const diffMinutes = Math.round(diffSeconds / 60);
    if (Math.abs(diffMinutes) < 1) return RELATIVE_TIME_FORMATTER.format(diffSeconds, "second");
    const diffHours = Math.round(diffMinutes / 60);
    if (Math.abs(diffHours) < 1) return RELATIVE_TIME_FORMATTER.format(diffMinutes, "minute");
    const diffDays = Math.round(diffHours / 24);
    if (Math.abs(diffDays) < 1) return RELATIVE_TIME_FORMATTER.format(diffHours, "hour");
    return RELATIVE_TIME_FORMATTER.format(diffDays, "day");
}
