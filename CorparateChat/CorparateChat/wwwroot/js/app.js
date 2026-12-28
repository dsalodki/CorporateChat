window.scrollToBottom = (element) => {
    if (element) {
        element.scrollTop = element.scrollHeight;
    }
};

window.setupScrollListener = (element, dotNetRef) => {
    if (!element || !dotNetRef) return;
    let loading = false;
    element.addEventListener('scroll', async () => {
        if (element.scrollTop < 80 && !loading) {
            loading = true;
            const oldScrollHeight = element.scrollHeight;
            const oldScrollTop = element.scrollTop;
            await dotNetRef.invokeMethodAsync('HandleScrollAsync', JSON.stringify({ oldScrollHeight, oldScrollTop }));
            loading = false;
        }
    });
};

window.getElementScrollHeight = (element) => {
    return element ? element.scrollHeight : 0;
};

window.scrollToBottomAfterRender = async (element) => {
    if (!element) return;
    await new Promise(r => setTimeout(r, 50));
    element.scrollTop = element.scrollHeight;
};

window.adjustScrollAfterTopLoad = (element, oldScrollHeight, oldScrollTop) => {
    if (!element) return;
    const newScrollHeight = element.scrollHeight;
    const heightDiff = newScrollHeight - oldScrollHeight;
    element.scrollTop = oldScrollTop + heightDiff;
};
