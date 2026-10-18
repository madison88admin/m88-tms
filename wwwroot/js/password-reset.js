(() => {
    const form = document.getElementById("reset-password-form");
    if (!form) return;

    const tokenHash = form.querySelector('[name="TokenHash"]');
    const accessToken = form.querySelector('[name="RecoveryAccessToken"]');
    const password = form.querySelector('[name="Password"]');
    const confirmPassword = form.querySelector('[name="ConfirmPassword"]');
    const submitButton = form.querySelector('button[type="submit"]');
    const description = document.getElementById("reset-password-description");
    const message = document.getElementById("reset-link-message");
    const operationStatus = document.getElementById("reset-operation-status");
    const requestLink = document.getElementById("request-reset-link");
    const fragment = new URLSearchParams(window.location.hash.slice(1));
    const fragmentAccessToken = fragment.get("access_token");
    const fragmentType = fragment.get("type");

    if (!tokenHash?.value && fragmentType === "recovery" && fragmentAccessToken && fragmentAccessToken.length <= 4096) {
        accessToken.value = fragmentAccessToken;
    }

    if (window.location.search || window.location.hash) {
        window.history.replaceState(null, "", window.location.pathname);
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

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (!form.reportValidity()) return;

        if (password.value !== confirmPassword.value) {
            showStatus("The new password and confirmation do not match.", false);
            confirmPassword.focus();
            return;
        }

        const supabaseUrl = form.dataset.supabaseUrl?.replace(/\/+$/, "");
        const anonKey = form.dataset.anonKey;
        if (!supabaseUrl || !anonKey) {
            showStatus("Password recovery is not configured correctly. Please contact support.", false);
            return;
        }

        submitButton.disabled = true;
        window.setTimeout(() => window.buttonFeedback?.start(submitButton), 0);
        if (operationStatus) operationStatus.hidden = true;

        let passwordUpdated = false;
        let recoveryTokenVerified = !tokenHash.value;
        try {
            let recoveryAccessToken = accessToken.value;
            if (tokenHash.value) {
                const verification = await requestJson(
                    supabaseUrl,
                    anonKey,
                    "/auth/v1/verify",
                    "POST",
                    { token_hash: tokenHash.value, type: "recovery" });
                recoveryAccessToken = verification.access_token || "";
                recoveryTokenVerified = !!recoveryAccessToken;
            }
            if (!recoveryAccessToken) throw new Error("The recovery link did not provide a valid access token.");

            const updatedUser = await requestJson(
                supabaseUrl,
                anonKey,
                "/auth/v1/user",
                "PUT",
                { password: password.value },
                recoveryAccessToken);
            passwordUpdated = true;
            if (!updatedUser.id || !updatedUser.email) {
                throw new Error("Supabase did not return the updated user's identity.");
            }

            const verifiedSession = await requestJson(
                supabaseUrl,
                anonKey,
                "/auth/v1/token?grant_type=password",
                "POST",
                { email: updatedUser.email, password: password.value });
            if (verifiedSession.user?.id !== updatedUser.id) {
                throw new Error("The updated password could not be verified for this account.");
            }

            password.value = "";
            confirmPassword.value = "";
            form.hidden = true;
            showStatus("Your password has been changed. You can now log in.", true);
        } catch (error) {
            if (passwordUpdated) {
                form.hidden = true;
                showStatus("Supabase accepted the password update, but we could not verify the new password. Try signing in with it; if it still does not work, request a new reset link.", false);
            } else if (error instanceof SupabaseRequestError && [400, 401, 403, 422].includes(error.status) && !recoveryTokenVerified) {
                form.hidden = true;
                if (requestLink) requestLink.hidden = false;
                showStatus("This password reset link is invalid, expired, or already used. Request a new link to continue.", false);
            } else if (error instanceof SupabaseRequestError && error.status === 429) {
                showStatus("Password recovery is temporarily rate-limited. Please wait before trying again.", false);
            } else {
                showStatus(error.message || "The password could not be changed. Please try again.", false);
            }
        } finally {
            window.buttonFeedback?.stop(submitButton);
            submitButton.disabled = false;
        }
    });

    async function requestJson(baseUrl, anonKey, path, method, body, bearerToken) {
        const headers = {
            apikey: anonKey,
            Authorization: `Bearer ${bearerToken || anonKey}`,
            "Content-Type": "application/json"
        };
        const response = await fetch(`${baseUrl}${path}`, {
            method,
            headers,
            body: JSON.stringify(body)
        });

        let result;
        try {
            result = await response.json();
        } catch {
            result = {};
        }

        if (!response.ok) {
            const errorMessage = result.message || result.msg || result.error_description || result.error;
            throw new SupabaseRequestError(response.status, errorMessage || "The password recovery request failed.");
        }
        return result;
    }

    function showStatus(text, success) {
        if (!operationStatus) return;
        operationStatus.textContent = text;
        operationStatus.className = success
            ? "auth-notice auth-notice-success"
            : "auth-notice auth-notice-error";
        operationStatus.setAttribute("role", success ? "status" : "alert");
        operationStatus.hidden = false;
    }
})();

class SupabaseRequestError extends Error {
    constructor(status, message) {
        super(message);
        this.status = status;
    }
}
