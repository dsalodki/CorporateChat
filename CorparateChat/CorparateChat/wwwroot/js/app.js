window.scrollToBottom = (element) => {
    if (element) {
        element.scrollTop = element.scrollHeight;
    }
};

window.setupScrollListener = (element, dotNetRef) => {
    if (!element || !dotNetRef) return;
    element.addEventListener('scroll', () => {
        if (element.scrollTop < 80) {
            dotNetRef.invokeMethodAsync('HandleScrollAsync');
        }
    });
};
