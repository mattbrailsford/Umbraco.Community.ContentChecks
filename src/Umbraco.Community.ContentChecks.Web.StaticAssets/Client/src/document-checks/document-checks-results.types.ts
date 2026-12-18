/** One line of the admin details table: a single check's result, as the results endpoint reports it. */
export interface CheckResultRow {
    /** The check type's name ("Required property"), or its alias when the check is no longer in any policy. */
    checkType: string;
    /** The policy's name and the check's own name, when the check is still in a policy. */
    policyName?: string;
    checkName?: string;
    /** The criterion a topic row is about; a topic's rolled-up passed row has none. */
    criterionName?: string;
    /** Markup snippets the criterion pointed at, when it had any. */
    snippets?: string[];
    /** Where it looked: block steps and property aliases, or "Page" when the check had no target. */
    where: string;
    level: string;
    status: "Pass" | "Warn" | "Fail" | "NotApplicable" | "NotEvaluated";
    message: string;
}
