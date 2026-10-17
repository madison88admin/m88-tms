(() => {
    const button = document.getElementById("exportFormsCsv");
    const dataElement = document.getElementById("myFormsData");
    if (!button || !dataElement) return;

    const csvCell = value => {
        let text = String(value ?? "").trim();
        if (/^[\t\r ]*[=+\-@]/.test(text)) text = `'${text}`;
        return `"${text.replaceAll('"', '""')}"`;
    };
    const get = (object, key) => {
        if (!object || typeof object !== "object") return undefined;
        const actualKey = Object.keys(object).find(candidate => candidate.toLowerCase() === key.toLowerCase());
        return actualKey === undefined ? undefined : object[actualKey];
    };
    const printable = value => value == null ? "" : typeof value === "object" ? JSON.stringify(value) : String(value);
    const parseFormData = record => {
        try {
            const value = get(record, "FormDataJson");
            return typeof value === "string" ? JSON.parse(value) : value || {};
        } catch {
            return {};
        }
    };

    const employeeQuestions = [
        "Which activity took the most time today? State the activity and approximate time.",
        "Is there any additional job or task that is not included above? If so, describe it.",
        "What, if anything, caused a delay or waiting time today?",
        "Which activity required rework or correction today? What caused the rework, if known?",
        "Which activities are performed repeatedly or follow the same steps most days?",
        "Which activity required work outside the main system or involved duplicate encoding? Describe briefly.",
        "What change could make the process clearer, faster, or less repetitive?"
    ];
    const managerQuestions = [
        "Does the activity log reasonably reflect the work performed for the role? If not, identify the specific difference and the reason.",
        "Are there recurring tasks or activities not captured in the employee log? If yes, list them.",
        "Which tasks commonly experience backlog, overtime, waiting, or rework? State the task and the observable reason, if known.",
        "Is current capacity generally sufficient for the observed workload? Explain using volume, time, backlog, seasonality, or other observable factors.",
        "Which process characteristics may support simplification, standardization, system improvement, or automation? (Do not assume automation is appropriate.)",
        "What constraints should be considered before changing the process? (e.g., approvals, controls, compliance, customer requirements, data quality, system limitations.)"
    ];

    const employeeActivityColumns = [
        ["Task", activity => get(activity, "task")],
        ["Other Task", activity => get(activity, "otherTask")],
        ["Start Time", activity => get(activity, "startTime")],
        ["End Time", activity => get(activity, "endTime")],
        ["Frequency (Periodic Tasks)", activity => get(activity, "frequency")],
        ["Volume (No. of Transactions)", activity => get(activity, "volume")],
        ["Duration (Minutes)", activity => hoursAsMinutes(get(activity, "durationHours"))],
        ["Waiting / Delay (Minutes)", activity => hoursAsMinutes(get(activity, "waitingHours"))],
        ["Delay Cause", activity => get(activity, "delayCause")],
        ["Other Delay Cause", activity => get(activity, "otherDelayCause")],
        ["Active Time (Duration – Waiting)", activity => hoursAsMinutes(get(activity, "activeHours"))],
        ["Average Time / Transaction (Active Time ÷ Volume)", activity => hoursAsMinutes(get(activity, "averageActiveHours"))],
        ["System / Tool Used", activity => get(activity, "systemUsed")],
        ["Work Mode", activity => get(activity, "workMode")]
    ];
    const managerActivityColumns = [
        ["Task / Process", activity => get(activity, "Task")],
        ["Task Percentage", activity => get(activity, "TaskPercentage")],
        ["Frequency", activity => get(activity, "Frequency")],
        ["Volume", activity => get(activity, "VolumePerDay")],
        ["Average Minutes / Instance", activity => get(activity, "AverageMinutes")],
        ["Start Time", activity => get(activity, "StartTime")],
        ["End Time", activity => get(activity, "EndTime")],
        ["Percentage of Team Performing", activity => get(activity, "TeamPercentage")],
        ["Consistent with Employee Log", activity => get(activity, "LogMatch")],
        ["Difference / Remarks", activity => get(activity, "Difference")],
        ["Main Waiting Cause", activity => get(activity, "WaitingCause")],
        ["Other Waiting Cause", activity => get(activity, "OtherCause")],
        ["Rework Percentage", activity => get(activity, "ReworkPercentage")],
        ["Work Mode", activity => get(activity, "WorkMode")],
        ["Basis", activity => get(activity, "Basis")]
    ];

    function hoursAsMinutes(value) {
        if (value == null || value === "") return "";
        const minutes = Number(value) * 60;
        return Number.isFinite(minutes) ? Number(minutes.toFixed(2)).toString() : "";
    }

    function getResponseParts(record, kind) {
        const formData = parseFormData(record);
        if (kind === "Employee") {
            const fields = get(formData, "fields") || {};
            const activities = get(formData, "activities") || [];
            const answers = get(formData, "answers") || [];
            return {
                formData,
                activities,
                answers,
                activityColumns: employeeActivityColumns,
                questions: employeeQuestions,
                sectionA: [
                    ["Employee Name", get(fields, "employeeName") ?? get(record, "Title")],
                    ["Department / Team", get(fields, "departmentTeam") ?? get(record, "Department")],
                    ["Position / Role", get(fields, "positionRole") ?? get(record, "Position")],
                    ["Immediate Supervisor", get(fields, "immediateSupervisor")],
                    ["Study Date", get(fields, "studyDate") ?? get(record, "StudyDate")],
                    ["Total Working Hours", get(fields, "totalWorkingHours")]
                ]
            };
        }

        const activities = get(formData, "Rows") || [];
        const answers = get(formData, "Answers") || [];
        return {
            formData,
            activities,
            answers,
            activityColumns: managerActivityColumns,
            questions: managerQuestions,
            sectionA: [
                ["Manager/Supervisor Name", get(formData, "SupervisorName") ?? get(record, "Title")],
                ["Department / Team", get(formData, "Department") ?? get(record, "Department")],
                ["Position / Role", get(formData, "Position") ?? get(record, "Position")],
                ["Team Headcount (FTE)", get(formData, "Headcount")],
                ["Employees Included", get(formData, "EmployeeCount")],
                ["Study Date", get(formData, "StudyDate") ?? get(record, "StudyDate")]
            ]
        };
    }

    button.addEventListener("click", async () => {
        const recordType = button.dataset.recordType || "Account";
        const formKind = button.dataset.formKind || "ManagerSupervisor";
        let records;
        try {
            records = JSON.parse(dataElement.textContent);
        } catch (error) {
            console.error("Could not read the saved responses for CSV export.", error);
            return;
        }
        if (!Array.isArray(records) || records.length === 0) return;

        const kind = formKind === "Employee" ? "Employee" : "ManagerSupervisor";
        const responses = records.map(record => ({ record, ...getResponseParts(record, kind) }));
        const activityColumns = kind === "Employee" ? employeeActivityColumns : managerActivityColumns;
        const questions = kind === "Employee" ? employeeQuestions : managerQuestions;
        const maxActivities = Math.max(0, ...responses.map(response => response.activities.length));
        const sectionAHeaders = responses[0].sectionA.map(([label]) => `Section A - ${label}`);
        const activityHeaders = Array.from({ length: maxActivities }, (_, index) =>
            activityColumns.map(([label]) => `Section B - Activity ${index + 1} - ${label}`)).flat();
        const questionHeaders = questions.map((question, index) => `Section C - ${index + 1}. ${question}`);
        const headers = [...sectionAHeaders, "Saved Date", ...activityHeaders, ...questionHeaders];
        const rows = [headers];

        for (const response of responses) {
            const row = response.sectionA.map(([, value]) => printable(value));
            row.push(printable(get(response.record, "CreatedAt")));
            for (let index = 0; index < maxActivities; index++) {
                const activity = response.activities[index];
                for (const [, getValue] of activityColumns) row.push(activity ? printable(getValue(activity)) : "");
            }
            for (let index = 0; index < questions.length; index++) {
                const answer = response.answers[index];
                row.push(printable(typeof answer === "string" ? answer : get(answer, "Response")));
            }
            rows.push(row);
        }

        const csv = "\uFEFF" + rows.map(row => row.map(csvCell).join(",")).join("\r\n");
        const blob = new Blob([csv], { type: "text/csv;charset=utf-8" });
        const date = new Date();
        const dateToken = `${date.getFullYear()}${String(date.getMonth() + 1).padStart(2, "0")}${String(date.getDate()).padStart(2, "0")}`;
        const fileToken = value => String(value || "").trim().replace(/[^a-z0-9]+/gi, "_").replace(/^_+|_+$/g, "") || "Unknown";
        const record = records[0];
        const department = get(record, "Department") || "Unknown";
        const title = get(record, "Title") || "Unknown";
        const surname = title.trim().split(/\s+/).at(-1) || "Unknown";
        const fileName = `TMS_${fileToken(department)}_${fileToken(recordType)}_${fileToken(surname)}_${dateToken}.csv`;

        if (window.showSaveFilePicker) {
            try {
                const fileHandle = await window.showSaveFilePicker({
                    suggestedName: fileName,
                    types: [{ description: "CSV file", accept: { "text/csv": [".csv"] } }]
                });
                const writable = await fileHandle.createWritable();
                await writable.write(blob);
                await writable.close();
                return;
            } catch (error) {
                if (error?.name === "AbortError") return;
                console.error("Could not save the CSV to the selected location.", error);
            }
        }

        const link = document.createElement("a");
        link.href = URL.createObjectURL(blob);
        link.download = fileName;
        document.body.append(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(link.href), 0);
    });
})();
