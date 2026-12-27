const observers = new Map();

export function observe(message, component) {
    const measure = () => {
        const lineHeight = parseFloat(getComputedStyle(message).lineHeight);
        component.invokeMethodAsync("SetOverflow", message.scrollHeight > Math.round(3 * lineHeight));
    };

    const resize = new ResizeObserver(measure);
    resize.observe(message);

    // Changing the text can leave the collapsed box exactly the same size.
    const content = new MutationObserver(measure);
    content.observe(message, { childList: true, characterData: true, subtree: true });
    observers.set(message.id, { resize, content });
}

export function disconnect(id) {
    const observersForMessage = observers.get(id);
    observersForMessage?.resize.disconnect();
    observersForMessage?.content.disconnect();
    observers.delete(id);
}
