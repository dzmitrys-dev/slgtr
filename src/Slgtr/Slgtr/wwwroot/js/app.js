// The two things the interface needs from the browser itself: storage that survives a reload and the clipboard.
const KEY = "slgtr.input";

export function loadInput() {
    try {
        const raw = sessionStorage.getItem(KEY);
        return raw ? JSON.parse(raw) : null;
    } catch {
        return null;
    }
}

export function saveInput(emails, now) {
    try {
        sessionStorage.setItem(KEY, JSON.stringify({ emails, now }));
    } catch {
        // A private window may refuse storage; the letters then stay in the text box for as long as the page is open.
    }
}

export async function copyText(text) {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        return legacyCopy(text);
    }
}

function legacyCopy(text) {
    const area = document.createElement("textarea");
    area.value = text;
    area.setAttribute("readonly", "");
    area.style.position = "fixed";
    area.style.opacity = "0";
    document.body.appendChild(area);
    area.select();
    let copied = false;
    try {
        copied = document.execCommand("copy");
    } catch {
        copied = false;
    }
    document.body.removeChild(area);
    return copied;
}
