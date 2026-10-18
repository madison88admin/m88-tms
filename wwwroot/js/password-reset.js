(() => {
    const form = document.getElementById("reset-password-form");
    if (!form) return;

    const tokenHash = form.querySelector('[name="TokenHash"]');
    const accessToken = form.querySelector('[name="RecoveryAccessToken"]');
    const description = document.getElementById("reset-password-description");
    const message = document.getElementById("reset-link-message");
    const requestLink = document.getElementById("request-reset-link");
    const fragment = new URLSearchParams(window.location.hash.slice(1));
    const fragmentAccessToken = fragment.get("access_token");
    const fragmentType = fragment.get("type");

    if (!tokenHash?.value && fragmentType === "recovery" && fragmentAccessToken && fragmentAccessToken.length <= 4096) {
        accessToken.value = fragmentAccessToken;
    }

    if (tokenHash?.value || accessToken?.value) {
        form.hidden = false;
        if (description) description.hidden = false;
        if (message) message.hidden = true;
        if (requestLink) requestLink.hidden = true;
    } else {
        if (message) {
            message.textContent = "This password reset link is invalid, expired, or already used. Request a new link to continue.";
            message.setAttribute("role", "alert");
        }
        if (requestLink) requestLink.hidden = false;
    }

    if (window.location.search || window.location.hash) {
        window.history.replaceState(null, "", window.location.pathname);
    }
})();
