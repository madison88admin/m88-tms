(() => {
    const form = document.getElementById("validationForm");
    const department = document.getElementById("Department");
    const position = document.getElementById("Position");
    const rows = document.getElementById("taskRows");
    const roleMap = JSON.parse(document.getElementById("department-roles").textContent);
    let taskCatalog = [];
    let taskCatalogLoaded = false;
    let taskCatalogUnavailable = false;
    fetch("/core-task-catalog.json")
        .then(response => {
            if (!response.ok) throw new Error(`Task catalog request failed (${response.status}).`);
            return response.json();
        })
        .then(data => {
            if (!Array.isArray(data)) throw new Error("Task catalog has an invalid format.");
            taskCatalog = data;
        })
        .catch(error => {
            taskCatalogUnavailable = true;
            console.error("Could not load task catalog; enabling the fallback task option.", error);
        })
        .finally(() => {
            taskCatalogLoaded = true;
            updateTaskChoices();
        });

    const supervisorName = document.getElementById("SupervisorName");
    supervisorName?.addEventListener("input", () => {
        const start = supervisorName.selectionStart;
        const end = supervisorName.selectionEnd;
        supervisorName.value = supervisorName.value
            .toLowerCase()
            .replace(/(^|[ .'-])([a-z])/g, (_, separator, letter) => separator + letter.toUpperCase());
        supervisorName.setSelectionRange(start, end);
    });

    const headcount = document.querySelector(".headcount-input");
    const validateHeadcount = () => {
        const value = Number(headcount.value);
        headcount.setCustomValidity(headcount.value.trim() && Number.isFinite(value) && (value < 0.5 || value % 0.5 !== 0)
            ? "Headcount must use 0.5 FTE increments."
            : "");
    };
    headcount?.addEventListener("input", validateHeadcount);
    headcount?.addEventListener("blur", () => {
        const value = Number(headcount.value);
        if (headcount.value.trim() !== "" && Number.isFinite(value)) {
            headcount.value = value.toFixed(1);
        }
        validateHeadcount();
    });
    document.querySelectorAll(".headcount-step").forEach(button => {
        button.addEventListener("click", () => {
            const current = Number(headcount.value) || 0;
            headcount.value = Math.max(0, current + Number(button.dataset.step)).toFixed(1);
            headcount.dispatchEvent(new Event("input", { bubbles: true }));
        });
    });

    const selectOptions = (name, values) =>
        `<select name="Rows[INDEX].${name}" id="Rows_INDEX__${name}" class="${name === "WaitingCause" ? "waiting-cause" : ""}" required aria-label="${name}">` +
        `<option value="">Choose ${name.toLowerCase()}</option>${values.map(([label, value]) => `<option value="${value}">${label}</option>`).join("")}</select>`;

    const timeField = (name, label) => {
        const hours = Array.from({ length: 12 }, (_, index) => {
            const hour = index + 1;
            return `<option value="${hour}">${String(hour).padStart(2, "0")}</option>`;
        }).join("");
        const minutes = Array.from({ length: 60 }, (_, minute) =>
            `<option value="${minute}">${String(minute).padStart(2, "0")}</option>`).join("");

        return `<span class="time-period-label">${label}</span>
            <div class="time-parts">
                <select class="time-hour" aria-label="${label} hour" required><option value=""></option>${hours}</select>
                <span aria-hidden="true">:</span>
                <select class="time-minute" aria-label="${label} minute" required><option value=""></option>${minutes}</select>
                <select class="time-meridiem" aria-label="${label} AM or PM" required><option value=""></option><option value="AM">AM</option><option value="PM">PM</option></select>
            </div>`;
    };

    const timeRange = () =>
        `<div class="time-range-editor" data-time-range>
            ${timeField("StartTime", "Start")}
            ${timeField("EndTime", "End")}
            <input type="hidden" name="Rows[INDEX].StartTime" id="Rows_INDEX__StartTime" class="time-value">
            <input type="hidden" name="Rows[INDEX].EndTime" id="Rows_INDEX__EndTime" class="time-value">
        </div><span class="field-error" data-time-error></span>`;

    const percentInput = (name, label, min) =>
        `<div class="input-suffix compact-suffix"><input type="number" name="Rows[INDEX].${name}" id="Rows_INDEX__${name}" min="${min}" max="100" step="0.01" required aria-label="${label}" ><span>%</span></div>`;

    function rowMarkup(index) {
        const frequencies = [["Daily", "Daily"], ["Weekly", "Weekly"], ["Monthly", "Monthly"]];
        const periodic = [["Weekly", "Weekly"], ["Monthly", "Monthly"]];
        const yesNo = [["Yes", "Yes"], ["No", "No"]];
        const causes = [
            ["Approval", "Approval"],
            ["Missing / Awaiting Information", "Missing / Awaiting Information"],
            ["System Issue or Response", "System Issue or Response"],
            ["External Party (Customer / Vendor)", "External Party (Customer / Vendor)"],
            ["Other (Specify)", "Other (Specify)"],
            ["None", "None"]
        ];
        const modes = [["Manual", "Manual"], ["System-assisted", "System-assisted"], ["Both", "Both"]];
        const bases = [["System Report", "System Report"], ["Observed", "Observed"], ["Estimate", "Estimate"]];

        return `<tr class="task-row">
            <td><select name="Rows[INDEX].Task" id="Rows_INDEX__Task" class="core-task" required aria-label="Task or process"><option value=""></option></select></td>
            <td>${percentInput("TaskPercentage", "Task percentage", "1")}</td>
            <td>${selectOptions("Frequency", frequencies)}</td>
            <td><input type="number" name="Rows[INDEX].VolumePerDay" id="Rows_INDEX__VolumePerDay" min="1" step="1" required aria-label="Volume per day" ></td>
            <td><input type="number" name="Rows[INDEX].AverageMinutes" id="Rows_INDEX__AverageMinutes" min="1" step="1" required aria-label="Average minutes per instance" ></td>
            <td>${timeRange()}</td>
            <td>${selectOptions("PeriodicFrequency", periodic)}</td>
            <td>${percentInput("TeamPercentage", "Percentage of team performing", "1")}</td>
            <td>${selectOptions("LogMatch", yesNo)}</td>
            <td><input name="Rows[INDEX].Difference" id="Rows_INDEX__Difference" maxlength="1000" required aria-label="Difference or remarks" placeholder="Add a remark"></td>
            <td>${selectOptions("WaitingCause", causes)}<input name="Rows[INDEX].OtherCause" id="Rows_INDEX__OtherCause" class="other-cause" maxlength="300" aria-label="Specify other waiting cause" placeholder="Specify other" hidden></td>
            <td>${percentInput("ReworkPercentage", "Rework percentage", "1")}</td>
            <td>${selectOptions("WorkMode", modes)}</td>
            <td>${selectOptions("Basis", bases)}</td>
            <td><button class="remove-row" type="button" aria-label="Remove task row">×</button></td>
        </tr>`.replaceAll("INDEX", String(index));
    }

    function updateRoles() {
        const selectedRoles = [...(roleMap[department.value] || [])].sort((a, b) => a.localeCompare(b));
        const savedPosition = position.dataset.selectedPosition || "";
        position.replaceChildren(new Option("Choose a position or role", ""));
        selectedRoles.forEach(role => position.add(new Option(role, role)));
        position.value = selectedRoles.includes(savedPosition) ? savedPosition : "";
        position.dataset.selectedPosition = "";
        updateTaskChoices();
    }

    function updateTaskChoices() {
        const catalogEntry = taskCatalog.find(item => item.position === position.value);
        const tasks = catalogEntry?.tasks || (taskCatalogLoaded ? ["Other task (describe in remarks)"] : []);
        for (const select of form.querySelectorAll(".core-task")) {
            const oldValue = select.value || select.dataset.savedTask || "";
            select.replaceChildren(new Option("Choose a task or process", ""));
            const options = [...tasks];
            if (taskCatalogUnavailable && oldValue && !options.includes(oldValue)) options.unshift(oldValue);
            options.forEach(task => select.add(new Option(task, task)));
            if (options.includes(oldValue)) select.value = oldValue;
            select.disabled = tasks.length === 0;
            if (taskCatalogLoaded) select.dataset.savedTask = "";
        }
    }

    function updateTotals() {
        const taskPercents = [];
        const teamPercents = [];
        const reworkPercents = [];
        let volume = 0;
        let minutes = 0;
        let taskDurationMinutes = 0;
        let hasVolume = false;
        let hasMinutes = false;
        let hasTaskDuration = false;

        for (const row of rows.querySelectorAll(".task-row")) {
            const value = name => row.querySelector(`[name$=".${name}"]`)?.value.trim() ?? "";
            const number = name => Number.parseFloat(value(name));
            if (value("TaskPercentage")) taskPercents.push(number("TaskPercentage"));
            if (value("TeamPercentage")) teamPercents.push(number("TeamPercentage"));
            if (value("ReworkPercentage")) reworkPercents.push(number("ReworkPercentage"));
            if (value("VolumePerDay")) hasVolume = true;
            if (value("AverageMinutes")) hasMinutes = true;
            volume += number("VolumePerDay") || 0;
            minutes += number("AverageMinutes") || 0;
            const start = value("StartTime");
            const end = value("EndTime");
            if (start && end) {
                hasTaskDuration = true;
                taskDurationMinutes += Math.max(0, timeToMinutes(end) - timeToMinutes(start));
            }
        }

        const average = values => values.length
            ? `${(values.reduce((sum, value) => sum + value, 0) / values.length).toFixed(2).replace(/\.?0+$/, "")}%`
            : "—";
        document.getElementById("totalTaskPercent").textContent = average(taskPercents);
        document.getElementById("totalVolume").textContent = hasVolume ? String(volume) : "";
        document.getElementById("totalMinutes").textContent = hasMinutes ? `${minutes} min (${(minutes / 60).toFixed(3)} hours)` : "";
        const durationHours = taskDurationMinutes / 60;
        const hoursLabel = durationHours.toFixed(2).replace(/\.?0+$/, "");
        document.getElementById("totalTaskDuration").textContent = hasTaskDuration ? `${hoursLabel} ${durationHours === 1 ? "Hour" : "Hours"}` : "";
        document.getElementById("averageTeamPercent").textContent = average(teamPercents);
        document.getElementById("averageReworkPercent").textContent = average(reworkPercents);
    }

    function syncOtherCause(row) {
        const cause = row.querySelector(".waiting-cause");
        const other = row.querySelector(".other-cause");
        if (!cause || !other) return;
        other.hidden = cause.value !== "Other (Specify)";
        other.required = !other.hidden;
        if (other.hidden) other.value = "";
    }

    function renumberRows() {
        [...rows.querySelectorAll(".task-row")].forEach((row, index) => {
            for (const field of row.querySelectorAll("[name]")) {
                field.name = field.name.replace(/Rows\[\d+\]/, `Rows[${index}]`);
                field.id = field.id.replace(/Rows_\d+__/, `Rows_${index}__`);
            }
        });
    }

    department.addEventListener("change", updateRoles);
    position.addEventListener("change", updateTaskChoices);
    document.getElementById("addRow").addEventListener("click", () => {
        const index = rows.querySelectorAll(".task-row").length;
        rows.insertAdjacentHTML("beforeend", rowMarkup(index));
        updateTaskChoices();
        updateTotals();
        rows.lastElementChild.querySelector(".core-task").focus();
    });

    rows.addEventListener("click", event => {
        const button = event.target.closest(".remove-row");
        if (!button) return;
        if (rows.querySelectorAll(".task-row").length <= 1) {
            button.setAttribute("aria-label", "At least one task row is required");
            return;
        }
        button.closest(".task-row").remove();
        renumberRows();
        updateTotals();
    });

    rows.addEventListener("change", event => {
        if (event.target.matches(".waiting-cause")) syncOtherCause(event.target.closest(".task-row"));
        if (event.target.closest("[data-time-range]")) syncTimeRange(event.target.closest(".task-row"));
        updateTotals();
    });
    rows.addEventListener("input", updateTotals);

    const isPercentageInput = field =>
        field instanceof HTMLInputElement && field.type === "number" && field.name.endsWith("Percentage");
    function validatePercentageInput(field, showMessage = true) {
        const hasValue = field.value.trim() !== "";
        const value = Number(field.value);
        const invalid = hasValue && (!Number.isFinite(value) || value < 1 || value > 100);
        const message = invalid ? "Enter a percentage from 1 to 100." : "";
        field.setCustomValidity(message);
        if (invalid) field.setAttribute("aria-invalid", "true");
        else field.removeAttribute("aria-invalid");

        const error = field.closest("td")?.querySelector(".field-error");
        if (error) {
            if (showMessage || !invalid) error.textContent = message;
            error.setAttribute("aria-live", "polite");
        }
    }
    rows.querySelectorAll('input[type="number"][name$="Percentage"]').forEach(field => validatePercentageInput(field, false));
    rows.addEventListener("input", event => {
        if (isPercentageInput(event.target)) validatePercentageInput(event.target);
    });
    rows.addEventListener("change", event => {
        if (isPercentageInput(event.target)) validatePercentageInput(event.target);
    });

    form.addEventListener("keydown", event => {
        const field = event.target;
        if (event.key === "Enter" && field.matches("input, select") && field.type !== "submit") {
            event.preventDefault();
            const fields = [...form.querySelectorAll("input:not([type=hidden]):not([type=button]):not([type=submit]), select, textarea")]
                .filter(item => !item.disabled && !item.hidden && item.offsetParent !== null);
            fields[fields.indexOf(field) + 1]?.focus();
            return;
        }
        if (field.type === "number" &&
            (["e", "E", "+", "-"].includes(event.key) ||
                (event.key === "." && field.step === "1"))) {
            event.preventDefault();
        }
    });
    form.addEventListener("paste", event => {
        const field = event.target;
        if (field.type !== "number") return;
        const value = event.clipboardData?.getData("text").trim() ?? "";
        if (!/^\d*\.?\d*$/.test(value) || (field.step === "1" && value.includes("."))) {
            event.preventDefault();
        }
    });

    let messageTimeout;
    const validationSummary = form.querySelector(".validation-summary");
    if (validationSummary.classList.contains("is-visible")) {
        messageTimeout = setTimeout(() => {
            validationSummary.replaceChildren();
            validationSummary.classList.remove("is-visible");
        }, 10000);
    }
    function showSaveMessage(message) {
        const summary = validationSummary;
        summary.textContent = message;
        summary.classList.add("is-visible");
        clearTimeout(messageTimeout);
        messageTimeout = setTimeout(() => {
            summary.textContent = "";
            summary.classList.remove("is-visible");
        }, 10000);
    }

    function csvCell(value) {
        let text = String(value ?? "");
        if (/^[\t\r ]*[=+\-@]/.test(text)) text = `'${text}`;
        return `"${text.replaceAll('"', '""')}"`;
    }

    function downloadCsv() {
        const headers = [
            "Record Type", "Supervisor Name", "Department / Team", "Position / Role", "Team Headcount (FTE)",
            "Employees Included", "Study Date", "Task / Process", "Task Percentage", "Frequency", "Volume / Day",
            "Average Minutes / Instance", "Start Time", "End Time", "Periodic Frequency", "Percentage of Team Performing",
            "Consistent with Employee Log", "Difference / Remarks", "Main Waiting Cause", "Other Cause",
            "Rework (% of Transactions)", "Work Mode", "Basis", "Question", "Response"
        ];
        const metadata = [
            document.getElementById("SupervisorName").value,
            document.getElementById("Department").value,
            document.getElementById("Position").value,
            document.getElementById("Headcount").value,
            document.getElementById("EmployeeCount").value,
            document.getElementById("StudyDate").value
        ];
        const records = [headers];

        for (const row of rows.querySelectorAll(".task-row")) {
            const value = name => {
                const field = row.querySelector(`[name$=".${name}"]`);
                return field?.value || (name === "Task" ? field?.dataset.savedTask : "") || "";
            };
            records.push([
                "Task", ...metadata, value("Task"), value("TaskPercentage"), value("Frequency"), value("VolumePerDay"),
                value("AverageMinutes"), value("StartTime"), value("EndTime"), value("PeriodicFrequency"),
                value("TeamPercentage"), value("LogMatch"), value("Difference"), value("WaitingCause"),
                value("OtherCause"), value("ReworkPercentage"), value("WorkMode"), value("Basis"), "", ""
            ]);
        }

        form.querySelectorAll('[name^="Answers["]').forEach((field, index) => {
            if (!field.name.endsWith(".Response")) return;
            records.push([
                "Question", ...metadata, ...Array(16).fill(""),
                field.labels?.[0]?.textContent?.trim() || `Question ${index + 1}`, field.value
            ]);
        });

        const csv = "\uFEFF" + records.map(record => record.map(csvCell).join(",")).join("\r\n");
        const blob = new Blob([csv], { type: "text/csv;charset=utf-8" });
        const link = document.createElement("a");
        const supervisor = metadata[0].trim().replace(/[^a-z0-9_-]+/gi, "_").replace(/^_+|_+$/g, "") || "Supervisor";
        link.href = URL.createObjectURL(blob);
        link.download = `Supervisor_Validation_${supervisor}_${metadata[5] || ""}.csv`;
        document.body.append(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(link.href), 0);
    }

    const saveCsvButton = document.getElementById("saveCsvButton");
    saveCsvButton.addEventListener("click", () => {
        for (const row of rows.querySelectorAll(".task-row")) syncTimeRange(row);
        if (form.querySelector(".core-task:disabled")) {
            showSaveMessage("Task choices are still loading. Please wait a moment, then save again.");
            return;
        }
        rows.querySelectorAll('input[type="number"][name$="Percentage"]').forEach(field => validatePercentageInput(field, true));
        if (!form.checkValidity()) {
            showSaveMessage("Please fill all fields");
            validationSummary.focus();
            return;
        }
        downloadCsv();
    });

    form.addEventListener("submit", event => {
        for (const row of rows.querySelectorAll(".task-row")) syncTimeRange(row);
        if (form.querySelector(".core-task:disabled")) {
            event.preventDefault();
            showSaveMessage("Task choices are still loading. Please wait a moment, then save again.");
            return;
        }
        rows.querySelectorAll('input[type="number"][name$="Percentage"]').forEach(field => validatePercentageInput(field, true));
        if (form.checkValidity()) return;
        event.preventDefault();
        const summary = form.querySelector(".validation-summary");
        showSaveMessage("Please fill all fields");
        summary.focus();
    });

    const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
    let draftTimeout;
    let savingDraft = false;
    let draftDirty = false;
    let activeDraftSave = Promise.resolve(false);
    const saveDraft = () => {
        if (!form.dataset.draftUrl) return Promise.resolve(false);
        if (savingDraft) {
            draftDirty = true;
            return activeDraftSave;
        }
        savingDraft = true;
        activeDraftSave = (async () => {
            let succeeded = true;
            do {
                draftDirty = false;
                for (const row of rows.querySelectorAll(".task-row")) syncTimeRange(row);
                const data = new FormData(form);
                for (const select of form.querySelectorAll(".core-task:disabled")) {
                    if (!data.has(select.name)) data.append(select.name, select.dataset.savedTask || select.value || "");
                }
                try {
                    const response = await fetch(form.dataset.draftUrl, {
                        method: "POST",
                        headers: { "Content-Type": "application/x-www-form-urlencoded;charset=UTF-8", "RequestVerificationToken": token || "" },
                        body: new URLSearchParams(data)
                    });
                    succeeded = response.ok;
                    if (!succeeded) console.warn("Draft autosave failed.");
                } catch (error) {
                    succeeded = false;
                    console.warn("Draft autosave failed.", error);
                }
            } while (draftDirty && succeeded);
            return succeeded;
        })().finally(() => {
            savingDraft = false;
        });
        return activeDraftSave;
    };
    const scheduleDraft = () => {
        draftDirty = true;
        clearTimeout(draftTimeout);
        draftTimeout = setTimeout(saveDraft, 700);
    };
    form.addEventListener("input", scheduleDraft);
    form.addEventListener("change", scheduleDraft);
    document.getElementById("addRow").addEventListener("click", scheduleDraft);
    rows.addEventListener("click", event => {
        if (event.target.closest(".remove-row")) scheduleDraft();
    });
    form.addEventListener("submit", event => {
        if (!form.checkValidity()) return;
        clearTimeout(draftTimeout);
        for (const row of rows.querySelectorAll(".task-row")) syncTimeRange(row);
    });

    function timeToMinutes(value) {
        const [hour, minute] = value.split(":").map(Number);
        return hour * 60 + minute;
    }

    function syncTimeRange(row) {
        const editor = row.querySelector("[data-time-range]");
        if (!editor) return;

        const starts = [...editor.querySelectorAll(".time-hour, .time-minute, .time-meridiem")].slice(0, 3);
        const ends = [...editor.querySelectorAll(".time-hour, .time-minute, .time-meridiem")].slice(3);
        const to24Hour = ([hourField, minuteField, meridiemField]) => {
            if (!hourField.value || minuteField.value === "" || !meridiemField.value) return "";
            let hour = Number(hourField.value) % 12;
            if (meridiemField.value === "PM") hour += 12;
            return `${String(hour).padStart(2, "0")}:${String(minuteField.value).padStart(2, "0")}`;
        };

        const startValue = to24Hour(starts);
        const endValue = to24Hour(ends);
        const values = editor.querySelectorAll(".time-value");
        values[0].value = startValue;
        values[1].value = endValue;

        const endInput = ends[0];
        const error = row.querySelector("[data-time-error]");
        const invalidRange = Boolean(startValue && endValue && endValue <= startValue);
        endInput.setCustomValidity(invalidRange ? "End time must be later than start time." : "");
        error.textContent = invalidRange ? "End time must be later than start time." : "";
    }

    function initializeTimeRange(row) {
        const editor = row.querySelector("[data-time-range]");
        if (!editor) return;
        const values = [...editor.querySelectorAll(".time-value")];
        const controls = [...editor.querySelectorAll(".time-hour, .time-minute, .time-meridiem")];

        values.forEach((input, index) => {
            const match = /^(\d{2}):(\d{2})/.exec(input.value);
            if (!match) return;
            const hour24 = Number(match[1]);
            const hour12 = hour24 % 12 || 12;
            const offset = index * 3;
            controls[offset].value = String(hour12);
            controls[offset + 1].value = String(Number(match[2]));
            controls[offset + 2].value = hour24 >= 12 ? "PM" : "AM";
        });
    }

    for (const row of rows.querySelectorAll(".task-row")) initializeTimeRange(row);
    for (const row of rows.querySelectorAll(".task-row")) syncOtherCause(row);
    for (const row of rows.querySelectorAll(".task-row")) syncTimeRange(row);
    rows.querySelectorAll(".core-task").forEach(select => select.disabled = true);
    updateRoles();
    updateTotals();
})();
