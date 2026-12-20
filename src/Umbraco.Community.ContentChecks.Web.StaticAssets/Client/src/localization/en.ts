export default {
    contentChecksActions: {
        suggestAFix: "Suggest a fix",
        apply: "Apply",
        tryAnother: "Try another",
        tryAgain: "Try again",
        replace: "Replace",
        undo: "Undo",
    },
    contentChecksLabels: {
        wholePage: "Whole page",
        result: "Result",
        level: "Level",
        check: "Check",
        where: "Where",
        checkResults: "Check results",
        toFix: "To fix",
        current: "Current",
        currentNotSaved: "Current (not saved yet)",
        suggested: "Suggested",
        checked: "Checked",
        empty: "Empty",
        places: (count: number) => `${count} places`,
        // One place or many reads the same in English; a function key keeps room for other languages' plurals.
        appliedPending: (count: number) => (count === 1 ? "1 applied, save to keep" : `${count} applied, save to keep`),
        whatsChecked: "What's checked",
    },
    contentChecksSuggest: {
        writing: "Writing a suggestion and checking it. This can take up to 20 seconds.",
        fixes: (text: string) => `Fixes: ${text}`,
        stillToFix: (text: string) => `Still to fix: ${text}`,
        checkedAfterSave: (text: string) => `Checked after you save: ${text}`,
        // The AI's reason often ends in its own punctuation, so a full stop is added only when it doesn't.
        declined: (reason: string) => {
            const trimmed = reason.trim();
            if (!trimmed) return "No suggestion. This needs facts only you know.";
            return `No suggestion. This needs facts only you know: ${/[.!?…]$/.test(trimmed) ? trimmed : `${trimmed}.`}`;
        },
        noPassingValue:
            "Couldn't find a value that passes the checks for this field. Try again, or write this one yourself.",
        nothingToFix: "This looks fixed already. Save and check again.",
        unavailable: "Suggestions aren't available for this field.",
        rateLimited: (seconds?: number) =>
            seconds === undefined
                ? "You've asked for 10 suggestions in the last minute. Try again shortly."
                : `You've asked for 10 suggestions in the last minute. Try again in ${seconds} ${seconds === 1 ? "second" : "seconds"}.`,
        failed: (reason: string) =>
            reason ? `Couldn't write a suggestion. ${reason}` : "Couldn't write a suggestion.",
        applied: "Applied. Save the page to keep it.",
        applyFailed: "Couldn't apply the suggestion.",
        undoFailed: "Couldn't undo the suggestion.",
        replaceHeadline: "Replace your changes?",
        replaceBody: (field: string) =>
            `You changed <strong>${field}</strong> after this suggestion was written. Applying it replaces what you typed.`,
        replaceBodyUnnamed:
            "You changed this field after this suggestion was written. Applying it replaces what you typed.",
        undoReplaceBody: (field: string) =>
            `You changed <strong>${field}</strong> after this suggestion was applied. Undoing it replaces what you typed.`,
        undoReplaceBodyUnnamed:
            "You changed this field after this suggestion was applied. Undoing it replaces what you typed.",
        notCheckableWithoutLanguage:
            "This field is different in each language, and no language was given to check a suggestion in. Open the page in a language and try again.",
        failureTransient: "The AI service is busy.",
        failureRateLimited: "The AI service is limiting requests. Try again in a moment.",
        failureAuthentication: "The AI service isn't set up correctly. Ask an administrator to check it.",
        failureBlocked: "The AI service wouldn't write this one.",
        failureUnknown: "Something went wrong.",
    },
    contentChecksStatus: {
        pass: "Pass",
        warn: "Warn",
        fail: "Fail",
        notApplicable: "Not applicable",
        notChecked: "Not checked",
    },
    contentChecksLevels: {
        mandatory: "Mandatory",
        recommended: "Recommended",
        optional: "Optional",
    },
    contentChecksDetails: {
        loadFailed: "We couldn't load the details. Close and open them to try again.",
        noResults: "No results to show.",
        levelOf: (level: string) => `Level: ${level}`,
        showPassed: (count: number) => (count === 1 ? `Show ${count} passed check` : `Show ${count} passed checks`),
        hidePassed: (count: number) => (count === 1 ? "Hide passed check" : "Hide passed checks"),
    },
    ccFieldGroups: {
        criteriaLabel: "Criteria",
        altTextQualityLabel: "Alt text quality",
        linkTextLabel: "Link text",
        titleLabel: "Page title",
        descriptionLabel: "Meta description",
    },
};
