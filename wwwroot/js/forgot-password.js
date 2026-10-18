(() => {
    const form = document.getElementById("forgot-password-form");
    const status = document.getElementById("password-recovery-status");
    if (!form || !status) return;

    const email = form.querySelector('input[type="email"]');
    const button = form.querySelector('button[type="submit"]');
    if (!email || !button) return;

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (!form.reportValidity()) return;

        const supabaseUrl = form.dataset.supabaseUrl?.replace(/\/+$/, "");
        const anonKey = form.dataset.anonKey;
        const redirectUrl = form.dataset.redirectUrl;
        if (!supabaseUrl || !anonKey || !redirectUrl) {
            showStatus("Password recovery is not configured correctly. Please contact support.", false);
            return;
        }

        button.disabled = true;
        window.setTimeout(() => window.buttonFeedback?.start(button), 0);
        status.hidden = true;

        try {
            const response = await fetch(
                `${supabaseUrl}/auth/v1/recover?redirect_to=${encodeURIComponent(redirectUrl)}`,
                {
                    method: "POST",
                    headers: {
                        apikey: anonKey,
                        Authorization: `Bearer ${anonKey}`,
                        "Content-Type": "application/json"
                    },
                    body: JSON.stringify({ email: email.value.trim() })
                });

            if (response.ok) {
                showStatus("If an account exists for that email, a password reset link will be sent shortly.", true);
                return;
            }

            const error = await readError(response);
            if (response.status === 429) {
                const retryAfter = Number(response.headers.get("Retry-After"));
                const waitText = Number.isFinite(retryAfter) && retryAfter > 0
                    ? ` Please wait ${retryAfter} seconds before trying again.`
                    : " Please wait before trying again.";
                showStatus(`Password recovery is temporarily rate-limited.${waitText}`, false);
            } else {
                showStatus(error || "Password recovery is temporarily unavailable. Please try again later.", false);
            }
        } catch {
            showStatus("Could not connect to the password recovery service. Check your connection and try again.", false);
        } finally {
            window.buttonFeedback?.stop(button);
            button.disabled = false;
        }
    });

    function showStatus(message, success) {
        status.textContent = message;
        status.className = success ? "auth-notice auth-notice-success" : "auth-notice auth-notice-error";
        status.setAttribute("role", success ? "status" : "alert");
        status.hidden = false;
    }

    async function readError(response) {
        try {
            const body = await response.json();
            return body.message || body.msg || body.error_description || body.error || "";
        } catch {
            return "";
        }
    }
})();
