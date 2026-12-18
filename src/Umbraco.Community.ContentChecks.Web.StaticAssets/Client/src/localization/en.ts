export default {
    contentChecks: {
        suggestAFix: "Suggest a fix",
    },
    contentChecksLabels: {
        wholePage: "Whole page",
        result: "Result",
        level: "Level",
        check: "Check",
        where: "Where",
        checkResults: "Check results",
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
