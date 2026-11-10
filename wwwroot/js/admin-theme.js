(() => {
    const storageKey = "madison88-theme";
    const toggle = document.querySelector(".admin-nav-toggle");
    const root = document.documentElement;

    function currentTheme() {
        return root.getAttribute("data-theme") === "dark" ? "dark" : "light";
    }

    function applyTheme(theme, persist) {
        root.setAttribute("data-theme", theme);
        if (toggle) toggle.textContent = theme === "dark" ? "Light mode" : "Dark mode";

        if (persist) {
            try {
                localStorage.setItem(storageKey, theme);
            } catch (error) {
                console.error("Unable to save the theme preference.", error);
            }
        }

        window.dispatchEvent(new CustomEvent("madison88-theme-change", { detail: { theme } }));
    }

    // Wait for other page scripts that restore the saved theme before labelling the toggle.
    document.addEventListener("DOMContentLoaded", () => applyTheme(currentTheme(), false));

    if (!toggle) return;

    toggle.addEventListener("click", (event) => {
        event.preventDefault();
        applyTheme(currentTheme() === "dark" ? "light" : "dark", true);
    });
})();
