window.chatInputHelper = {
    setupChatInput: (element, dotNetRef) => {
        if (!element || !dotNetRef) return;
        element.addEventListener('keydown', (e) => {
            if (e.key === 'Enter') {
                if (e.shiftKey) {
                    return;
                } else {
                    e.preventDefault();
                    dotNetRef.invokeMethodAsync('HandleEnterKeyAsync');
                }
            }
        });
    },
    clearInput: (element) => {
        if (element) {
            element.value = '';
        }
    }
};
