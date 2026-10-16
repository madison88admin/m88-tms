(() => {
    const form = document.getElementById("employeeResearchForm");
    const department = document.getElementById("departmentTeam");
    const position = document.getElementById("positionRole");
    const rows = document.getElementById("activityRows");
    const roleMap = JSON.parse(document.getElementById("department-roles").textContent);
    const message = document.getElementById("formMessage");
    const activityMessage = document.getElementById("activityMessage");
    const draftStatus = document.getElementById("draftStatus");
    const draftToken = form.querySelector('input[name="__RequestVerificationToken"]')?.value || "";
    let taskCatalog = [];
    let taskCatalogLoaded = false;
    let draftTimer;
    let draftQueue = Promise.resolve(true);

    const taskCatalogRequest = fetch("/core-task-catalog.json")
        .then(response => {
            if (!response.ok) throw new Error("Task list could not be loaded.");
            return response.json();
        })
        .then(items => {
            if (!Array.isArray(items)) throw new Error("Task list has an invalid format.");
            taskCatalog = items;
        })
        .catch(error => {
            console.error("Could not load the employee task list.", error);
        })
        .finally(() => {
            taskCatalogLoaded = true;
            if (position.value) updateTaskChoices();
        });

    const escapeHtml = value => String(value ?? "").replace(/[&<>"']/g, character => ({
        "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
    })[character]);
    const allRows = () => [...rows.querySelectorAll("tr.activity-row")];

    function updatePositions(savedPosition = "") {
        const options = roleMap[department.value] || [];
        position.replaceChildren(new Option("Choose a position or role", ""));
        [...options].sort((left, right) => left.localeCompare(right)).forEach(role => position.add(new Option(role, role)));
        position.disabled = options.length === 0;
        position.value = options.includes(savedPosition) ? savedPosition : "";
        updateTaskChoices();
    }

    function taskOptionsMarkup(selectedTask = "") {
        const catalogEntry = taskCatalog.find(item => item.position === position.value);
        const tasks = catalogEntry?.tasks || [];
        const choices = [...tasks];
        if (selectedTask && !choices.includes(selectedTask) && selectedTask !== "Other task") choices.unshift(selectedTask);
        return `<option value="">Choose a core task</option>${choices.map(task => `<option value="${escapeHtml(task)}">${escapeHtml(task)}</option>`).join("")}<option value="Other task">Other task</option>`;
    }

    function updateTaskChoices() {
        for (const select of rows.querySelectorAll(".task-select")) {
            const selected = select.value || select.dataset.savedTask || "";
            select.innerHTML = taskOptionsMarkup(selected);
            select.value = selected === "Other task" || [...select.options].some(option => option.value === selected) ? selected : "";
            select.disabled = !taskCatalogLoaded || !position.value;
            toggleOtherTask(select);
        }
    }

    function rowMarkup(index, initial = {}) {
        const prefix = `activities[${index}]`;
        return `<tr class="activity-row">
            <td><select class="task-select" name="${prefix}.Task" required aria-label="Core task">${taskOptionsMarkup(initial.task || "")}</select><input class="other-task" name="${prefix}.OtherTask" placeholder="Describe the other task" aria-label="Specify other task" hidden></td>
            <td><input type="time" class="start-time" name="${prefix}.StartTime" required aria-label="Start time"></td>
            <td><input type="time" class="end-time" name="${prefix}.EndTime" required aria-label="End time"></td>
            <td><select name="${prefix}.Frequency" required aria-label="Frequency"><option value="">Choose frequency</option><option>Daily</option><option>Weekly</option><option>Monthly</option></select></td>
            <td><input type="number" name="${prefix}.Volume" min="0" step="1" required aria-label="Volume"></td>
            <td><input type="number" class="duration-hours" name="${prefix}.DurationHours" min="0" step="0.01" readonly required aria-label="Duration in hours"></td>
            <td><input type="number" name="${prefix}.WaitingHours" min="0" step="0.01" required aria-label="Waiting or delay in hours"></td>
            <td><select class="delay-cause" name="${prefix}.DelayCause" required aria-label="Delay cause"><option value="">Choose cause</option><option value="A">A = Approval</option><option value="B">B = Missing / awaiting information</option><option value="C">C = System issue or response</option><option value="D">D = External party (customer / vendor)</option><option value="E">E = Other (specify)</option><option value="N">N = None</option></select><input class="other-delay" name="${prefix}.OtherDelayCause" placeholder="Specify other cause" aria-label="Specify other delay cause" hidden></td>
            <td><input class="active-time" name="${prefix}.ActiveHours" readonly aria-label="Active time in hours"></td>
            <td><input class="average-time" name="${prefix}.AverageActiveHours" readonly aria-label="Average active time per transaction"></td>
            <td><input class="system-input" name="${prefix}.SystemUsed" required placeholder="N/A if none" aria-label="System or tool used"></td>
            <td><select name="${prefix}.WorkMode" required aria-label="Work mode"><option value="">Choose work mode</option><option>Manual</option><option>System-assisted</option><option>Both</option></select></td>
            <td><button type="button" class="remove-activity" aria-label="Remove activity row">×</button></td>
        </tr>`;
    }

    function addRow(initial = {}) {
        const index = allRows().length;
        rows.insertAdjacentHTML("beforeend", rowMarkup(index, initial));
        const row = rows.lastElementChild;
        for (const [key, selector] of Object.entries({
            startTime: ".start-time", endTime: ".end-time", frequency: '[name$=".Frequency"]',
            volume: '[name$=".Volume"]', waitingHours: '[name$=".WaitingHours"]', delayCause: ".delay-cause",
            otherDelayCause: ".other-delay", systemUsed: ".system-input", workMode: '[name$=".WorkMode"]'
        })) {
            const field = row.querySelector(selector);
            if (field && initial[key] !== undefined) field.value = initial[key];
        }
        updateTaskChoices();
        const task = row.querySelector(".task-select");
        if (initial.task) task.dataset.savedTask = initial.task;
        task.value = initial.task || "";
        if (initial.otherTask) row.querySelector(".other-task").value = initial.otherTask;
        if (initial.otherDelayCause) row.querySelector(".other-delay").value = initial.otherDelayCause;
        toggleOtherTask(task);
        toggleOtherDelay(row.querySelector(".delay-cause"));
        recalculate(row);
        return row;
    }

    function toggleOtherTask(select) {
        const field = select.closest("tr")?.querySelector(".other-task");
        if (!field) return;
        field.hidden = select.value !== "Other task";
        field.required = !field.hidden;
        if (field.hidden) field.value = "";
    }

    function toggleOtherDelay(select) {
        const field = select.closest("tr")?.querySelector(".other-delay");
        if (!field) return;
        field.hidden = select.value !== "E";
        field.required = !field.hidden;
        if (field.hidden) field.value = "";
    }

    function recalculate(row) {
        const start = row.querySelector(".start-time").value;
        const end = row.querySelector(".end-time").value;
        let duration = 0;
        if (start && end) {
            const toMinutes = value => {
                const [hour, minute] = value.split(":").map(Number);
                return hour * 60 + minute;
            };
            let elapsed = toMinutes(end) - toMinutes(start);
            if (elapsed < 0) elapsed += 24 * 60;
            duration = elapsed / 60;
        }
        const durationField = row.querySelector(".duration-hours");
        durationField.value = start && end ? duration.toFixed(2) : "";
        durationField.setCustomValidity(start && end && duration <= 0 ? "End time must be after start time." : "");
        const waitingField = row.querySelector('[name$=".WaitingHours"]');
        const waiting = Number(waitingField.value) || 0;
        const exceedsDuration = waitingField.value !== "" && waiting > duration;
        waitingField.setCustomValidity(exceedsDuration ? "Waiting time cannot exceed duration." : "");
        const active = Math.max(duration - waiting, 0);
        row.querySelector(".active-time").value = durationField.value === "" ? "" : active.toFixed(2);
        const volume = Number(row.querySelector('[name$=".Volume"]').value) || 0;
        row.querySelector(".average-time").value = durationField.value === "" ? "" : (volume ? active / volume : 0).toFixed(2);
        updateTotals();
        if (exceedsDuration) activityMessage.textContent = "Waiting / delay time cannot exceed the activity duration.";
        else if (!allRows().some(item => item.querySelector('[name$=".WaitingHours"]').validity.customError)) activityMessage.textContent = "";
    }

    function updateTotals() {
        const totals = { volume: 0, duration: 0, waiting: 0, active: 0 };
        for (const row of allRows()) {
            totals.volume += Number(row.querySelector('[name$=".Volume"]').value) || 0;
            totals.duration += Number(row.querySelector(".duration-hours").value) || 0;
            totals.waiting += Number(row.querySelector('[name$=".WaitingHours"]').value) || 0;
            totals.active += Number(row.querySelector(".active-time").value) || 0;
        }
        document.getElementById("totalVolume").textContent = String(totals.volume);
        document.getElementById("totalDuration").textContent = totals.duration.toFixed(2);
        document.getElementById("totalWaiting").textContent = totals.waiting.toFixed(2);
        document.getElementById("totalActive").textContent = totals.active.toFixed(2);
        document.getElementById("totalAverage").textContent = (totals.volume ? totals.active / totals.volume : 0).toFixed(2);
        const expected = Number(document.getElementById("totalWorkingHours").value);
        const mismatch = expected > 0 && totals.duration > 0 && Math.abs(totals.duration - expected) > 0.01;
        if (mismatch && !activityMessage.textContent.includes("Waiting / delay"))
            activityMessage.textContent = `Logged duration should total ${expected} hour${expected === 1 ? "" : "s"}.`;
        else if (!mismatch && !allRows().some(row => row.querySelector('[name$=".WaitingHours"]').validity.customError))
            activityMessage.textContent = "";
        return { ...totals, expected };
    }

    function collectData() {
        const fields = Object.fromEntries(["employeeName", "departmentTeam", "positionRole", "immediateSupervisor", "studyDate", "totalWorkingHours"]
            .map(id => [id, document.getElementById(id).value]));
        const activities = allRows().map(row => Object.fromEntries([
            ["task", row.querySelector(".task-select").value], ["otherTask", row.querySelector(".other-task").value],
            ["startTime", row.querySelector(".start-time").value], ["endTime", row.querySelector(".end-time").value],
            ["frequency", row.querySelector('[name$=".Frequency"]').value], ["volume", row.querySelector('[name$=".Volume"]').value],
            ["durationHours", row.querySelector(".duration-hours").value], ["waitingHours", row.querySelector('[name$=".WaitingHours"]').value],
            ["delayCause", row.querySelector(".delay-cause").value], ["otherDelayCause", row.querySelector(".other-delay").value],
            ["activeHours", row.querySelector(".active-time").value], ["averageActiveHours", row.querySelector(".average-time").value],
            ["systemUsed", row.querySelector(".system-input").value], ["workMode", row.querySelector('[name$=".WorkMode"]').value]
        ]));
        const answers = [...form.querySelectorAll('textarea[name="answers"]')].map(field => field.value);
        return { fields, activities, answers };
    }

    function restoreDraft(saved) {
        try {
            if (!saved) return null;
            for (const [id, value] of Object.entries(saved.fields || {})) {
                const field = document.getElementById(id);
                if (field) field.value = value;
            }
            updatePositions(saved.fields?.positionRole || "");
            rows.replaceChildren();
            (saved.activities?.length ? saved.activities : [{}]).forEach(activity => addRow(activity));
            form.querySelectorAll('textarea[name="answers"]').forEach((field, index) => field.value = saved.answers?.[index] || "");
            return saved;
        } catch (error) {
            console.warn("Could not restore the employee draft.", error);
            return null;
        }
    }

    function saveDraft() {
        if (!form.dataset.draftUrl) return Promise.resolve(false);
        const payload = JSON.stringify(collectData());
        draftStatus.textContent = "Saving draft to your account…";
        draftQueue = draftQueue.catch(() => false).then(async () => {
            try {
                const response = await fetch(form.dataset.draftUrl, {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": draftToken
                    },
                    body: payload
                });
                if (!response.ok) throw new Error(`Draft save failed (${response.status}).`);
                draftStatus.textContent = "Draft saved to your account.";
                return true;
            } catch (error) {
                draftStatus.textContent = "Draft could not be saved. Your current entries remain on this page.";
                console.warn("Could not save the employee draft.", error);
                return false;
            }
        });
        return draftQueue;
    }

    async function saveCompletedRecord() {
        const url = new URL(form.dataset.saveUrl, window.location.origin);
        if (form.dataset.submissionId) url.searchParams.set("id", form.dataset.submissionId);
        const response = await fetch(url, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": draftToken
            },
            body: JSON.stringify(collectData())
        });
        const result = await response.json().catch(() => ({}));
        if (!response.ok) throw new Error(result.message || "The form could not be saved. Check your connection and try again.");
        if (result.id) form.dataset.submissionId = result.id;
        draftStatus.textContent = "Completed form saved to your account.";
    }

    function scheduleDraft() {
        if (!form.dataset.draftUrl) return;
        draftStatus.textContent = "Saving draft to your account…";
        clearTimeout(draftTimer);
        draftTimer = setTimeout(() => { void saveDraft(); }, 500);
    }

    function csvCell(value) {
        let text = String(value ?? "");
        if (/^[\t\r ]*[=+\-@]/.test(text)) text = `'${text}`;
        return `"${text.replaceAll('"', '""')}"`;
    }

    function buildCsv() {
        const data = collectData();
        const headers = ["Record Type", "Employee Name", "Department / Team", "Position / Role", "Immediate Supervisor", "Study Date", "Total Working Hours", "Core Task", "Other Task", "Start Time", "End Time", "Frequency", "Volume", "Duration (Hours)", "Waiting / Delay (Hours)", "Delay Cause", "Other Delay Cause", "Active Time (Hours)", "Average Active Time / Transaction", "System / Tool Used", "Work Mode", "Question", "Response"];
        const metadata = [data.fields.employeeName, data.fields.departmentTeam, data.fields.positionRole, data.fields.immediateSupervisor, data.fields.studyDate, data.fields.totalWorkingHours];
        const records = [headers];
        data.activities.forEach(activity => records.push([
            "Activity", ...metadata, activity.task, activity.otherTask, activity.startTime, activity.endTime, activity.frequency,
            activity.volume, activity.durationHours, activity.waitingHours, activity.delayCause, activity.otherDelayCause,
            activity.activeHours, activity.averageActiveHours, activity.systemUsed, activity.workMode, "", ""
        ]));
        [...form.querySelectorAll('textarea[name="answers"]')].forEach((field, index) => records.push([
            "Question", ...metadata, ...Array(14).fill(""), field.labels?.[0]?.textContent?.trim() || `Question ${index + 1}`, field.value
        ]));
        return "\uFEFF" + records.map(record => record.map(csvCell).join(",")).join("\r\n");
    }

    function buildReportHtml() {
        const data = collectData();
        const labels = ["Employee Name", "Department / Team", "Position / Role", "Immediate Supervisor", "Study Date", "Total Working Hours"];
        const keys = ["employeeName", "departmentTeam", "positionRole", "immediateSupervisor", "studyDate", "totalWorkingHours"];
        const details = keys.map((key, index) => `<div><strong>${labels[index]}</strong><span>${escapeHtml(data.fields[key])}</span></div>`).join("");
        const activities = data.activities.map(activity => `<tr><td>${escapeHtml(activity.task === "Other task" ? activity.otherTask : activity.task)}</td><td>${escapeHtml(activity.startTime)}–${escapeHtml(activity.endTime)}</td><td>${escapeHtml(activity.frequency)}</td><td>${escapeHtml(activity.volume)}</td><td>${escapeHtml(activity.durationHours)}</td><td>${escapeHtml(activity.waitingHours)}</td><td>${escapeHtml(activity.delayCause)}${activity.otherDelayCause ? `: ${escapeHtml(activity.otherDelayCause)}` : ""}</td><td>${escapeHtml(activity.activeHours)}</td><td>${escapeHtml(activity.averageActiveHours)}</td><td>${escapeHtml(activity.systemUsed)}</td><td>${escapeHtml(activity.workMode)}</td></tr>`).join("");
        const questions = [...form.querySelectorAll('textarea[name="answers"]')].map((field, index) => `<section><h2>${index + 1}. ${escapeHtml(field.labels?.[0]?.textContent?.replace("*", "").trim())}</h2><p>${escapeHtml(field.value).replaceAll("\n", "<br>")}</p></section>`).join("");
        return `<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Employee One Working Day Research Form</title><style>body{font:14px/1.5 "Segoe UI",Arial,sans-serif;color:#233347;margin:24px}main{max-width:1200px;margin:auto}h1,h2{color:#153b5b}h1{margin-bottom:4px}.meta{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px}.meta div,section{padding:12px;border:1px solid #dce5ee;border-radius:7px}.meta strong,.meta span{display:block}.meta strong{color:#64748b;font-size:11px;text-transform:uppercase}table{width:100%;border-collapse:collapse;font-size:11px;margin:12px 0 22px}th,td{border:1px solid #dce5ee;padding:7px;text-align:left;vertical-align:top}th{background:#eaf1f7;color:#153b5b}section{margin:10px 0}section h2{font-size:14px;margin:0 0 6px}section p{margin:0;white-space:normal}@media print{body{margin:0}main{max-width:none}}</style></head><body><main><h1>Employee One Working Day Research Form</h1><p>Completed workday activity record</p><div class="meta">${details}</div><h2>Activity Log</h2><table><thead><tr><th>Core Task</th><th>Start–End</th><th>Frequency</th><th>Volume</th><th>Duration (Hours)</th><th>Waiting / Delay (Hours)</th><th>Delay Cause</th><th>Active Time</th><th>Average Active Time / Transaction</th><th>System / Tool Used</th><th>Work Mode</th></tr></thead><tbody>${activities}</tbody></table><h2>End-of-Day Questions</h2>${questions}<script>window.addEventListener('load',()=>window.print())</script></main></body></html>`;
    }

    function openPrintReport(printWindow) {
        const reportHtml = buildReportHtml()
            .replace("window.addEventListener('load',()=>window.print())", "window.addEventListener('load',()=>setTimeout(()=>{window.focus();window.print()},250))")
            .replace("</head>", "<style>.print-note{margin:24px 0 0;color:#64748b;font-size:12px;text-align:center}@media print{.print-note{display:none}}</style></head>")
            .replace("</body>", "<p class=\"print-note\">Choose Save as PDF in the print dialog to save a PDF copy, or choose a printer to print.</p></body>");
        printWindow.document.open();
        printWindow.document.write(reportHtml);
        printWindow.document.close();
    }

    function validateForm() {
        for (const row of allRows()) recalculate(row);
        const invalidFields = [...form.querySelectorAll(":invalid")];
        form.querySelectorAll(".invalid-field").forEach(field => field.classList.remove("invalid-field"));
        invalidFields.forEach(field => field.classList.add("invalid-field"));
        if (invalidFields.length) {
            message.textContent = "Please complete all required fields and correct the highlighted values.";
            invalidFields[0].focus();
            return false;
        }
        const total = updateTotals();
        if (total.expected && Math.abs(total.duration - total.expected) > 0.01) {
            message.textContent = `Activity durations must total ${total.expected} hour${total.expected === 1 ? "" : "s"}.`;
            activityMessage.textContent = message.textContent;
            document.getElementById("activity-heading").scrollIntoView({ behavior: "smooth", block: "center" });
            return false;
        }
        message.textContent = "";
        activityMessage.textContent = "";
        return true;
    }

    department.addEventListener("change", () => { updatePositions(); scheduleDraft(); });
    position.addEventListener("change", () => { updateTaskChoices(); scheduleDraft(); });
    document.getElementById("totalWorkingHours").addEventListener("change", () => { updateTotals(); scheduleDraft(); });
    document.getElementById("addActivity").addEventListener("click", () => {
        if (!taskCatalogLoaded) {
            activityMessage.textContent = "Loading the task list. Please wait a moment.";
            return;
        }
        addRow();
        scheduleDraft();
    });
    rows.addEventListener("input", event => {
        const row = event.target.closest(".activity-row");
        if (row) recalculate(row);
        if (event.target.matches("input, select")) event.target.classList.remove("invalid-field");
        scheduleDraft();
    });
    rows.addEventListener("change", event => {
        const row = event.target.closest(".activity-row");
        if (!row) return;
        if (event.target.matches(".task-select")) toggleOtherTask(event.target);
        if (event.target.matches(".delay-cause")) toggleOtherDelay(event.target);
        recalculate(row);
        scheduleDraft();
    });
    rows.addEventListener("click", event => {
        const remove = event.target.closest(".remove-activity");
        if (!remove) return;
        if (allRows().length <= 1) {
            activityMessage.textContent = "At least one activity row is required.";
            return;
        }
        remove.closest("tr").remove();
        allRows().forEach((row, index) => row.querySelectorAll("[name]").forEach(field => {
            field.name = field.name.replace(/activities\[\d+\]/, `activities[${index}]`);
        }));
        updateTotals();
        scheduleDraft();
    });
    form.addEventListener("input", event => {
        if (event.target.matches("input, select, textarea")) {
            event.target.classList.remove("invalid-field");
            message.textContent = "";
            scheduleDraft();
        }
    });
    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (!taskCatalogLoaded) {
            message.textContent = "The task list is still loading. Please wait a moment and try again.";
            return;
        }
        if (!validateForm()) return;
        clearTimeout(draftTimer);
        const printWindow = window.open("", "_blank");
        if (!printWindow) {
            message.textContent = "Allow pop-ups for this site to open the print view.";
            return;
        }
        printWindow.document.write("<!doctype html><title>Preparing print view</title><p>Preparing your form for printing...</p>");
        try {
            await saveDraft();
            await saveCompletedRecord();
        } catch (error) {
            printWindow.close();
            message.textContent = error.message;
            return;
        }
        openPrintReport(printWindow);
        message.textContent = "Print view opened. Choose Save as PDF to save a PDF copy, or select a printer.";
    });
    document.getElementById("exportCsv").addEventListener("click", async () => {
        if (!validateForm()) return;
        clearTimeout(draftTimer);
        await saveDraft();
        const data = collectData();
        const employee = (data.fields.employeeName || "Employee").trim().replace(/[^a-z0-9_-]+/gi, "_").replace(/^_+|_+$/g, "") || "Employee";
        const date = data.fields.studyDate || "";
        const link = document.createElement("a");
        link.href = URL.createObjectURL(new Blob([buildCsv()], { type: "text/csv;charset=utf-8" }));
        link.download = `Employee_Workday_${employee}_${date}.csv`;
        document.body.append(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(link.href), 1000);
        message.textContent = "Your editable CSV copy was downloaded.";
    });
    const logoutForm = document.getElementById("logoutForm");
    logoutForm.addEventListener("submit", async event => {
        event.preventDefault();
        clearTimeout(draftTimer);
        if (!(await saveDraft())) {
            message.textContent = "Your draft could not be saved. Check your connection and try logging out again.";
            return;
        }
        logoutForm.submit();
    });
    form.querySelectorAll("input, select, textarea").forEach(field => field.addEventListener("input", () => field.classList.remove("invalid-field")));

    taskCatalogRequest.then(() => {
        let savedDraft = null;
        try {
            savedDraft = JSON.parse(document.getElementById("saved-employee-draft").textContent);
        } catch (error) {
            console.warn("The signed-in employee's saved draft could not be read.", error);
        }
        const restored = restoreDraft(savedDraft);
        if (!restored) {
            updatePositions();
            addRow();
            draftStatus.textContent = "Draft autosaves to your account as you work.";
        } else {
            draftStatus.textContent = "Your saved employee draft was restored.";
        }
        updateTotals();
    });
})();
