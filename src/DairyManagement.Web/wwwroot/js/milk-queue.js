(() => {
    'use strict';
    const root = document.getElementById('milk-queue');
    if (!root || !window.DairyOffline) return;
    const body = document.getElementById('milk-queue-body');
    const message = document.getElementById('milk-queue-message');
    let session;
    let entries = [];

    function notify(text, kind = 'info') {
        message.className = `alert alert-${kind}`;
        message.textContent = text;
        message.hidden = !text;
    }

    function cell(text) { const td = document.createElement('td'); td.textContent = text ?? ''; return td; }

    function render() {
        body.replaceChildren();
        if (!entries.length) {
            const row = document.createElement('tr'); const empty = cell('No entries are stored on this device for this account.');
            empty.colSpan = 7; empty.className = 'text-center text-muted py-4'; row.append(empty); body.append(row); return;
        }
        for (const entry of entries) {
            const payload = entry.payload || {};
            const row = document.createElement('tr');
            row.append(cell(payload.collectionDate || '—'), cell(payload.shiftType === 1 ? 'Morning' : payload.shiftType === 2 ? 'Evening' : '—'),
                cell(payload.milkType === 1 ? 'Cow' : payload.milkType === 2 ? 'Buffalo' : '—'), cell(payload.quantityLitres ?? '—'),
                cell(entry.status), cell(entry.message), cell(''));
            const actions = row.lastElementChild;
            if (entry.collectionId && ['synced', 'requiresReview'].includes(entry.status)) {
                const details = document.createElement('a'); details.className = 'btn btn-sm btn-outline-primary';
                details.href = `${root.dataset.detailsUrl}/${entry.collectionId}`; details.textContent = 'View'; actions.append(details);
            }
            if (['pending', 'syncing'].includes(entry.status)) {
                const retry = document.createElement('button'); retry.type = 'button'; retry.className = 'btn btn-sm btn-outline-success ms-1'; retry.textContent = 'Retry';
                retry.addEventListener('click', () => retryOne(entry)); actions.append(retry);
            }
            if (!entry.unreadable && !['synced', 'requiresReview'].includes(entry.status)) {
                const discard = document.createElement('button'); discard.type = 'button'; discard.className = 'btn btn-sm btn-outline-danger ms-1'; discard.textContent = 'Discard';
                discard.addEventListener('click', async () => {
                    if (!window.confirm('Remove this unsynced collection from this device?')) return;
                    await DairyOffline.discardEntry(entry); await refresh();
                }); actions.append(discard);
            }
            body.append(row);
        }
    }

    async function refresh() {
        entries = await DairyOffline.entriesFor(session);
        for (const entry of entries) {
            if (entry.status === 'syncing' && Date.now() - entry.createdAt > 60_000)
                await DairyOffline.updateEntry(entry, { status: 'pending', message: 'Previous sync was interrupted; safe to retry.' });
        }
        entries = await DairyOffline.entriesFor(session);
        render();
    }

    async function retry(selected) {
        const retryable = selected.filter(entry => ['pending', 'syncing'].includes(entry.status));
        if (!retryable.length) { notify('Rejected or conflicting entries need correction before a new entry is submitted.', 'warning'); return; }
        notify('Sending queued entries…');
        const result = await DairyOffline.syncEntries(session, retryable);
        await refresh();
        if (result.error) notify(result.error, 'warning');
        else notify(`${result.synced} entry(s) accepted or already synchronized.`, 'success');
    }

    async function retryOne(entry) { await retry([entry]); }

    document.getElementById('retry-all')?.addEventListener('click', async () => retry(entries));
    window.addEventListener('online', async () => {
        notify('Connection restored. Retrying pending entries…', 'info');
        await retry(entries);
    });
    window.addEventListener('offline', () => notify('Offline. Entries remain stored on this device.', 'warning'));

    (async () => {
        session = await DairyOffline.getSession(root, true);
        if (!session) { notify('Open the dairy portal while signed in before viewing this device queue.', 'warning'); return; }
        await refresh();
        if (navigator.onLine) {
            const pending = entries.filter(entry => ['pending', 'syncing'].includes(entry.status));
            if (pending.length) await retry(pending);
        }
    })().catch(error => notify(`Offline queue could not be read: ${error.message}`, 'danger'));
})();
