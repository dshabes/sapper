// Maps mouse input on the board to the character cell under the pointer.
// Blazor's mouse events do not say which text span was hit, so this reads the
// span's column and row from its data attributes and works out the character
// from the pointer's horizontal position. Only the pointer is handled here;
// the game rules and the cursor stay in C#.
export function attach(element, dotNet) {
    let pending = null;
    let scheduled = false;

    const send = (event, action) => {
        const span = event.target.closest("[data-row]");
        if (!span || !element.contains(span)) {
            return;
        }

        const text = span.textContent;
        const rect = span.getBoundingClientRect();
        const width = rect.width / text.length;
        const offset = Math.min(text.length - 1, Math.max(0, Math.floor((event.clientX - rect.left) / width)));

        dotNet.invokeMethodAsync("OnPointer", Number(span.dataset.col) + offset, Number(span.dataset.row), action);
    };

    element.addEventListener("mousedown", (event) => {
        if (event.button === 1) {
            event.preventDefault();
            return;
        }

        const action = event.button === 0 ? "Reveal" : event.button === 2 ? "Flag" : null;
        if (action === null) {
            return;
        }

        send(event, action);
    });

    // Hover moves the cursor, so it is sent at most once per animation frame.
    element.addEventListener("mousemove", (event) => {
        pending = event;
        if (scheduled) {
            return;
        }

        scheduled = true;
        requestAnimationFrame(() => {
            scheduled = false;
            send(pending, "Hover");
        });
    });

    element.addEventListener("contextmenu", (event) => event.preventDefault());
}
