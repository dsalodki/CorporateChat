window.fileUploadHelper = {
    triggerFileInput: (element) => {
        element.click();
    },
    readFileAsBase64: (element, fileName) => {
        console.log('[fileUploadHelper] readFileAsBase64:', fileName);
        return new Promise((resolve, reject) => {
            const files = element.files;
            console.log('[fileUploadHelper] files count:', files?.length);
            const file = Array.from(files).find(f => f.name === fileName);
            if (!file) { console.error('[fileUploadHelper] File not found:', fileName); reject('File not found'); return; }
            console.log('[fileUploadHelper] file size:', file.size, 'type:', file.type);
            const reader = new FileReader();
            reader.onload = () => {
                const base64 = reader.result.split(',')[1];
                console.log('[fileUploadHelper] base64 length:', base64?.length);
                resolve(base64);
            };
            reader.onerror = (e) => { console.error('[fileUploadHelper] FileReader error:', e); reject(e); };
            reader.readAsDataURL(file);
        });
    },
    getFilesInfo: (element) => {
        const files = element.files;
        if (!files || files.length === 0) return '[]';
        const result = [];
        for (let i = 0; i < files.length; i++) {
            result.push({
                name: files[i].name,
                size: files[i].size,
                type: files[i].type || 'application/octet-stream'
            });
        }
        console.log('[fileUploadHelper] getFilesInfo:', result);
        return JSON.stringify(result);
    }
};

window.clearFileInput = (element) => {
    element.value = '';
};
