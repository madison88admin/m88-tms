(() => {
    const timers = new WeakMap();
    const selector = 'button, input[type="button"], input[type="submit"], a.button, a.records-nav-link';

    function showLoading(control, duration) {
        if (control.matches(":disabled")) return;

        const previousTimer = timers.get(control);
        if (previousTimer) window.clearTimeout(previousTimer);

        control.classList.add("button-feedback-loading");
        control.setAttribute("aria-busy", "true");
        timers.set(control, window.setTimeout(() => {
            control.classList.remove("button-feedback-loading");
            control.removeAttribute("aria-busy");
            timers.delete(control);
        }, duration));
    }

    document.addEventListener("click", event => {
        const control = event.target.closest(selector);
        if (!control) return;

        const isNavigationOrSubmit = control.matches('input[type="submit"], button[type="submit"], a.button, a.records-nav-link');
        showLoading(control, isNavigationOrSubmit ? 1400 : 800);
    });

    document.addEventListener("submit", event => {
        if (event.submitter) showLoading(event.submitter, 1400);
    });
})();
