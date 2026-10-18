(() => {
    const timers = new WeakMap();
    const selector = 'button, input[type="button"], input[type="submit"], input[type="reset"], a[href]';

    function stopLoading(control) {
        const previousTimer = timers.get(control);
        if (previousTimer) window.clearTimeout(previousTimer);

        timers.delete(control);
        control.classList.remove("button-feedback-loading");
        control.removeAttribute("aria-busy");
    }

    function showLoading(control, duration) {
        if (control.matches(":disabled")) return;

        const previousTimer = timers.get(control);
        if (previousTimer) window.clearTimeout(previousTimer);

        control.classList.add("button-feedback-loading");
        control.setAttribute("aria-busy", "true");
        if (duration > 0) {
            timers.set(control, window.setTimeout(() => stopLoading(control), duration));
        }
    }

    window.buttonFeedback = { start: control => showLoading(control, 0), stop: stopLoading };

    document.addEventListener("click", event => {
        if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;

        const control = event.target.closest(selector);
        if (!control || control.matches(":disabled")) return;
        if (control instanceof HTMLAnchorElement
            && (control.target === "_blank" || control.hasAttribute("download")
                || control.getAttribute("href")?.startsWith("#"))) return;

        showLoading(control, 900);
    }, true);

    document.addEventListener("submit", event => {
        if (event.submitter) showLoading(event.submitter, event.defaultPrevented ? 1400 : 10000);
    });
})();
