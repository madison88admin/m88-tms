(() => {
    document.querySelectorAll("[data-password-toggle]").forEach(button => {
        button.addEventListener("click", () => {
            const input = document.getElementById(button.dataset.passwordToggle);
            if (!input) return;

            const showing = input.type === "password";
            input.type = showing ? "text" : "password";
            button.textContent = showing ? "Hide" : "Show";
            button.setAttribute("aria-label", showing ? "Hide password" : "Show password");
            button.setAttribute("aria-pressed", String(showing));
        });
    });

    const form = document.querySelector("[data-registration-form]");
    const sendButton = document.querySelector("[data-send-code]");
    const status = document.querySelector("[data-code-status]");
    if (!form || !sendButton || !status) return;

    let cooldownTimer;
    sendButton.addEventListener("click", async () => {
        const email = form.querySelector('input[type="email"]');
        if (!email.reportValidity()) {
            email.focus();
            return;
        }

        sendButton.disabled = true;
        sendButton.textContent = "Sending...";
        status.hidden = true;
        status.className = "auth-status";

        try {
            const token = form.querySelector('input[name="__RequestVerificationToken"]').value;
            const response = await fetch(form.dataset.sendCodeUrl, {
                method: "POST",
                headers: {
                    "Content-Type": "application/x-www-form-urlencoded",
                    "RequestVerificationToken": token
                },
                body: new URLSearchParams({ Email: email.value })
            });
            const result = await response.json();
            const smtpStatus = result.smtpStatus ? ` (SMTP status: ${result.smtpStatus})` : "";
            status.textContent = (result.message || "The verification email could not be sent.") + smtpStatus;
            status.classList.add(response.ok ? "auth-status-success" : "auth-status-error");
            status.hidden = false;

            if (response.ok || response.status === 429) {
                startCooldown(result.retryAfterSeconds || 60);
            } else {
                sendButton.disabled = false;
                sendButton.textContent = "Send Code to Company Email";
            }
        } catch {
            status.textContent = "The verification email could not be sent. Check your connection and try again.";
            status.classList.add("auth-status-error");
            status.hidden = false;
            sendButton.disabled = false;
            sendButton.textContent = "Send Code to Company Email";
        }
    });

    function startCooldown(seconds) {
        let remaining = seconds;
        sendButton.textContent = `Resend code in ${remaining}s`;
        cooldownTimer = window.setInterval(() => {
            remaining--;
            if (remaining <= 0) {
                window.clearInterval(cooldownTimer);
                sendButton.disabled = false;
                sendButton.textContent = "Send Code to Company Email";
            } else {
                sendButton.textContent = `Resend code in ${remaining}s`;
            }
        }, 1000);
    }
})();
