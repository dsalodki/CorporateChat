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

let _contextMenuHandler = null;

window.setupContextMenu = (dotNetRef) => {
    if (!dotNetRef) return;
    if (_contextMenuHandler) {
        document.body.removeEventListener('contextmenu', _contextMenuHandler);
    }
    _contextMenuHandler = async (e) => {
        const bubble = e.target.closest('.msg-bubble--context');
        if (!bubble) return;
        e.preventDefault();
        e.stopPropagation();
        const messageId = bubble.getAttribute('data-message-id');
        const x = e.clientX;
        const y = e.clientY;
        await dotNetRef.invokeMethodAsync('HandleContextMenuAsync', messageId?.toString() ?? '0', x, y);
    };
    document.body.addEventListener('contextmenu', _contextMenuHandler);
};

let _sendContextMenuHandler = null;
let _chatContextMenuBlocker = null;

window.setupSendContextMenu = (dotNetRef) => {
    if (!dotNetRef) return;

    // Block browser context menu on chat (except send button)
    if (_chatContextMenuBlocker) {
        document.body.removeEventListener('contextmenu', _chatContextMenuBlocker);
    }
    _chatContextMenuBlocker = (e) => {
        if (e.target.closest('.send-btn')) return;
        e.preventDefault();
    };
    document.body.addEventListener('contextmenu', _chatContextMenuBlocker);

    if (_sendContextMenuHandler) {
        document.body.removeEventListener('contextmenu', _sendContextMenuHandler);
    }
    _sendContextMenuHandler = (e) => {
        const btn = e.target.closest('.send-btn');
        if (!btn) return;
        e.preventDefault();
        e.stopPropagation();
        const x = e.clientX;
        const y = e.clientY;
        dotNetRef.invokeMethodAsync('HandleSendContextMenuAsync', x, y);
    };
    document.body.addEventListener('contextmenu', _sendContextMenuHandler);
};

window.setupContextMenuClicks = (dotNetRef) => {
    if (!dotNetRef) return;
    document.body.addEventListener('click', async (e) => {
        const item = e.target.closest('.context-menu-item');
        if (!item) return;
        e.preventDefault();
        e.stopPropagation();
        const action = item.getAttribute('data-action');
        await dotNetRef.invokeMethodAsync('HandleContextMenuClickAsync', action);
    });
};

window.hideContextMenu = () => {
    const menu = document.querySelector('.context-menu');
    if (menu) {
        menu.remove();
    }
};

window.scrollToElement = (container, selector) => {
    if (!container || !selector) return;
    const el = container.querySelector(selector);
    if (!el) return;
    el.scrollIntoView({ behavior: 'smooth', block: 'start' });
};

let _keyboardShortcutHandler = null;

window.setupKeyboardShortcuts = (dotNetRef) => {
    if (!dotNetRef) return;
    if (_keyboardShortcutHandler) {
        document.removeEventListener('keydown', _keyboardShortcutHandler);
    }
    _keyboardShortcutHandler = (e) => {
        // Ctrl+F or Cmd+F — toggle search (works with any keyboard layout)
        if ((e.ctrlKey || e.metaKey) && (e.code === 'KeyF' || e.key === 'f' || e.key === 'у')) {
            e.preventDefault();
            dotNetRef.invokeMethodAsync('HandleKeyboardShortcutAsync', 'toggleSearch');
            return;
        }
        // Escape — close search
        if (e.key === 'Escape' && e.target.tagName !== 'INPUT' && e.target.tagName !== 'TEXTAREA') {
            dotNetRef.invokeMethodAsync('HandleKeyboardShortcutAsync', 'closeSearch');
            return;
        }
    };
    document.addEventListener('keydown', _keyboardShortcutHandler);
};
