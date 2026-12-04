(() => {
    "use strict";

    const holder = document.getElementById("adminDashboardCharts");
    if (!holder || typeof Chart === "undefined") return;

    let data;
    try {
        data = JSON.parse(holder.textContent || "{}");
    } catch (error) {
        console.error("The dashboard chart data could not be read.", error);
        return;
    }

    const style = getComputedStyle(document.documentElement);
    const color = (name, fallback) => (style.getPropertyValue(name) || fallback).trim();
    const ink = color("--ink", "#17303f");
    const line = color("--line", "#d7e2e9");
    const navy = color("--navy", "#2d556e");
    const blue = color("--blue", "#3f7f9e");
    const accent = color("--admin-accent", "#f0b429");

    Chart.defaults.color = ink;
    Chart.defaults.font.family = "'Segoe UI', Arial, sans-serif";
    Chart.defaults.font.size = 12;
    Chart.defaults.plugins.legend.display = false;

    const common = {
        responsive: true,
        maintainAspectRatio: false,
        animation: { duration: 400 },
        plugins: {
            tooltip: {
                enabled: true,
                displayColors: false,
                backgroundColor: "#1d3442",
                titleColor: "#ffffff",
                bodyColor: "#ffffff",
                padding: 10,
                callbacks: {
                    label: context => {
                        const formatted = context.parsed.y !== undefined
                            ? context.parsed.y
                            : context.parsed;
                        return `${context.label}: ${formatted}`;
                    }
                }
            }
        }
    };

    const valueLabelsPlugin = {
        id: "adminValueLabels",
        afterDatasetsDraw(chart) {
            const { ctx } = chart;
            ctx.save();
            ctx.fillStyle = ink;
            ctx.font = "600 12px 'Segoe UI', Arial, sans-serif";
            ctx.textAlign = "center";
            ctx.textBaseline = "bottom";
            for (const meta of chart.getSortedVisibleDatasetMetas()) {
                for (const bar of meta.data) {
                    const value = Number(meta.controller.getParsed(bar.index).y ?? 0);
                    const position = bar.tooltipPosition();
                    ctx.fillText(String(value), position.x, position.y - 8);
                }
            }
            ctx.restore();
        }
    };

    function list(source, labelKey, valueKey) {
        return (Array.isArray(source) ? source : []).map(item => ({
            label: String(item[labelKey] ?? ""),
            value: Number(item[valueKey] ?? 0)
        }));
    }

    function showEmpty(canvas, message) {
        const holder = canvas.closest(".admin-chart-holder");
        if (!holder) return;
        canvas.hidden = true;
        holder.classList.add("is-empty");
        const label = document.createElement("p");
        label.className = "admin-chart-empty";
        label.setAttribute("role", "status");
        label.textContent = message;
        holder.appendChild(label);
    }

    const useValidationDepartments = data.mode === "supervisor" || data.mode === "manager";
    const departments = useValidationDepartments
        ? list(data.validationDepartments, "department", "submissionCount")
        : list(data.departments, "department", "responseCount");
    const departmentTitle = useValidationDepartments ? "Validations by department" : "Responses by department";
    const heading = document.getElementById("departmentChartTitle");
    if (heading) heading.textContent = departmentTitle;

    const departmentCanvas = document.getElementById("departmentChart");
    if (departmentCanvas) {
        if (departments.length === 0 || departments.every(item => item.value <= 0)) {
            showEmpty(departmentCanvas, useValidationDepartments
                ? "No validation submissions by department yet."
                : "No employee responses by department yet.");
        } else {
        new Chart(departmentCanvas, {
            type: "bar",
            data: {
                labels: departments.map(item => item.label),
                datasets: [{
                    label: "Count",
                    data: departments.map(item => item.value),
                    backgroundColor: blue,
                    hoverBackgroundColor: accent,
                    borderRadius: 5,
                    maxBarThickness: 38
                }]
            },
            options: {
                ...common,
                scales: {
                    x: { grid: { display: false }, ticks: { color: ink } },
                    y: { beginAtZero: true, ticks: { precision: 0, color: ink }, grid: { color: line } }
                }
            }
        });
        }
    }

    const daily = list(data.daily, "label", "value");
    const dailyCanvas = document.getElementById("dailyChart");
    if (dailyCanvas) {
        if (daily.length === 0 || daily.every(item => item.value <= 0)) {
            showEmpty(dailyCanvas, "No employee submissions recorded in the last 14 days.");
        } else {
        const dailyPeak = Math.max(1, ...daily.map(item => item.value));
        new Chart(dailyCanvas, {
            type: "bar",
            data: {
                labels: daily.map(item => item.label),
                datasets: [{
                    label: "Submissions",
                    data: daily.map(item => item.value),
                    backgroundColor: blue,
                    hoverBackgroundColor: accent,
                    borderRadius: 6,
                    maxBarThickness: 48
                }]
            },
            options: {
                ...common,
                layout: { padding: { top: 22 } },
                plugins: {
                    ...common.plugins,
                    legend: { display: false }
                },
                scales: {
                    x: { grid: { display: false }, ticks: { color: ink, maxRotation: 0, autoSkip: true } },
                    y: { beginAtZero: true, suggestedMax: dailyPeak + 1, ticks: { precision: 0, color: ink }, grid: { color: line } }
                }
            },
            plugins: [valueLabelsPlugin]
        });
        }
    }

    const delay = list(data.delayCauses, "label", "value");
    const delayCanvas = document.getElementById("delayChart");
    if (delayCanvas) {
        if (delay.length === 0 || delay.every(item => item.value <= 0)) {
            showEmpty(delayCanvas, "No employee waiting or delay causes recorded yet.");
        } else {
        new Chart(delayCanvas, {
            type: "doughnut",
            data: {
                labels: delay.map(item => item.label),
                datasets: [{
                    data: delay.map(item => item.value),
                    backgroundColor: ["#2d556e", "#3f7f9e", "#6aa6bf", "#8fb4c5", "#f0b429", "#d9922e"],
                    borderWidth: 2,
                    hoverOffset: 10,
                    hoverBorderWidth: 3
                }]
            },
            options: {
                ...common,
                cutout: "58%",
                plugins: {
                    ...common.plugins,
                    legend: {
                        display: true,
                        position: "bottom",
                        labels: { color: ink, boxWidth: 10, boxHeight: 10 }
                    }
                }
            }
        });
        }
    }

    const roles = list(data.roles, "label", "value");
    const roleCanvas = document.getElementById("roleChart");
    if (roleCanvas) {
        if (roles.length === 0 || roles.every(item => item.value <= 0)) {
            showEmpty(roleCanvas, "No accounts by role yet.");
        } else {
        new Chart(roleCanvas, {
            type: "doughnut",
            data: {
                labels: roles.map(item => item.label),
                datasets: [{
                    data: roles.map(item => item.value),
                    backgroundColor: ["#3f7f9e", "#2d556e", "#f0b429"],
                    borderWidth: 2,
                    hoverOffset: 10,
                    hoverBorderWidth: 3
                }]
            },
            options: {
                ...common,
                cutout: "58%",
                plugins: {
                    ...common.plugins,
                    legend: {
                        display: true,
                        position: "bottom",
                        labels: { color: ink, boxWidth: 10, boxHeight: 10 }
                    }
                }
            }
        });
        }
    }
})();
