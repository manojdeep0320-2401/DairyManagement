(() => {
    if ('serviceWorker' in navigator && window.isSecureContext)
        navigator.serviceWorker.register('/service-worker.js').catch(() => { });

    document.querySelector('[data-clear-milk-cache]')?.addEventListener('submit', async event => {
        const form = event.currentTarget;
        if (form.dataset.offlineCleared === 'true') return;
        event.preventDefault();
        try {
            const session = await window.DairyOffline.getSession(null, false);
            const entries = await window.DairyOffline.entriesFor(session);
            const unsynced = entries.filter(entry => !['synced', 'requiresReview'].includes(entry.status)).length;
            if (unsynced && !window.confirm(`${unsynced} unsynced collection(s) will remain on this device. They can be synced after this same account signs in again. Continue signing out?`)) return;
            await window.DairyOffline.clearUserCache(session);
        } catch { }
        form.dataset.offlineCleared = 'true'; form.requestSubmit();
    });
})();
