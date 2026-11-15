(() => {
    'use strict';
    const databaseName = 'DairyFlowMilkOffline-v1';
    const farmerCacheLifetime = 8 * 60 * 60 * 1000;
    let databasePromise;

    function openDatabase() {
        if (!databasePromise) {
            databasePromise = new Promise((resolve, reject) => {
                const request = indexedDB.open(databaseName, 2);
                request.onupgradeneeded = () => {
                    const db = request.result;
                    if (!db.objectStoreNames.contains('entries')) {
                        const entries = db.createObjectStore('entries', { keyPath: 'key' });
                        entries.createIndex('scope', 'scope', { unique: false });
                    }
                    if (!db.objectStoreNames.contains('farmers')) {
                        const farmers = db.createObjectStore('farmers', { keyPath: 'key' });
                        farmers.createIndex('scope', 'scope', { unique: false });
                    }
                    if (!db.objectStoreNames.contains('meta')) db.createObjectStore('meta', { keyPath: 'key' });
                    if (!db.objectStoreNames.contains('keys')) db.createObjectStore('keys', { keyPath: 'key' });
                };
                request.onsuccess = () => resolve(request.result);
                request.onerror = () => reject(request.error);
            });
        }
        return databasePromise;
    }

    async function requestResult(request) {
        return new Promise((resolve, reject) => {
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
    }

    async function allByIndex(storeName, indexName, key) {
        const db = await openDatabase();
        const transaction = db.transaction(storeName, 'readonly');
        return await requestResult(transaction.objectStore(storeName).index(indexName).getAll(key));
    }

    async function put(storeName, value) {
        const db = await openDatabase();
        const transaction = db.transaction(storeName, 'readwrite');
        transaction.objectStore(storeName).put(value);
        return new Promise((resolve, reject) => {
            transaction.oncomplete = () => resolve();
            transaction.onerror = () => reject(transaction.error);
            transaction.onabort = () => reject(transaction.error);
        });
    }

    async function addOnce(storeName, value) {
        const db = await openDatabase();
        const transaction = db.transaction(storeName, 'readwrite');
        const request = transaction.objectStore(storeName).add(value);
        let addError = null;
        request.onerror = event => { addError = request.error; event.preventDefault(); };
        return new Promise((resolve, reject) => {
            transaction.oncomplete = () => addError ? reject(addError) : resolve();
            transaction.onerror = () => reject(transaction.error);
            transaction.onabort = () => reject(transaction.error);
        });
    }

    async function remove(storeName, key) {
        const db = await openDatabase();
        const transaction = db.transaction(storeName, 'readwrite');
        transaction.objectStore(storeName).delete(key);
        return new Promise((resolve, reject) => {
            transaction.oncomplete = () => resolve();
            transaction.onerror = () => reject(transaction.error);
        });
    }

    async function getMeta(key) {
        const db = await openDatabase();
        return await requestResult(db.transaction('meta', 'readonly').objectStore('meta').get(key));
    }

    async function getEncryptionKey() {
        const db = await openDatabase();
        const tx = db.transaction('keys', 'readonly');
        const existing = await requestResult(tx.objectStore('keys').get('device-data-key'));
        if (existing?.cryptoKey) return existing.cryptoKey;
        const cryptoKey = await crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, false, ['encrypt', 'decrypt']);
        try {
            await addOnce('keys', { key: 'device-data-key', cryptoKey });
            return cryptoKey;
        } catch {
            const readDb = await openDatabase();
            const stored = await requestResult(readDb.transaction('keys', 'readonly').objectStore('keys').get('device-data-key'));
            if (stored?.cryptoKey) return stored.cryptoKey;
            throw new Error('Secure offline storage could not initialize.');
        }
    }

    async function encryptData(value) {
        const key = await getEncryptionKey();
        const iv = crypto.getRandomValues(new Uint8Array(12));
        const plain = new TextEncoder().encode(JSON.stringify(value));
        const ciphertext = await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, key, plain);
        const bytes = new Uint8Array(ciphertext);
        let binary = '';
        for (const byte of bytes) binary += String.fromCharCode(byte);
        return { iv: Array.from(iv), ciphertext: btoa(binary) };
    }

    async function decryptData(envelope) {
        if (!envelope) return null;
        const key = await getEncryptionKey();
        const binary = atob(envelope.ciphertext);
        const ciphertext = Uint8Array.from(binary, character => character.charCodeAt(0));
        const plain = await crypto.subtle.decrypt({ name: 'AES-GCM', iv: new Uint8Array(envelope.iv) }, key, ciphertext);
        return JSON.parse(new TextDecoder().decode(plain));
    }

    async function getSession(root, refresh = true) {
        const userId = root?.dataset.userId;
        const tenantId = root?.dataset.tenantId;
        if (navigator.onLine && refresh) {
            try {
                const response = await fetch('/MilkCollections/OfflineSession', { credentials: 'same-origin', headers: { Accept: 'application/json' } });
                if (response.ok) {
                    const data = await response.json();
                    if (data.userId && data.tenantId && data.requestToken) {
                        const session = { ...data, scope: `${data.tenantId}:${data.userId}`, updatedAt: Date.now() };
                        await put('meta', { key: 'active-session', value: { ...session, requestToken: null } });
                        return session;
                    }
                }
            } catch { }
        }
        if (userId && tenantId) {
            const saved = await getMeta('active-session');
            const session = saved?.value;
            return { userId, tenantId, scope: `${tenantId}:${userId}`, requestToken: session?.scope === `${tenantId}:${userId}` ? session.requestToken : null };
        }
        const saved = await getMeta('active-session');
        return saved?.value ?? null;
    }

    async function saveFarmerCache(session, rows, collectionDate) {
        const expiresAt = Date.now() + farmerCacheLifetime;
        const encryptedRows = await Promise.all(rows.map(async farmer => ({
            key: `${session.scope}:${farmer.id}`, scope: session.scope, collectionDate, expiresAt,
            encryptedData: await encryptData(farmer)
        })));
        const db = await openDatabase();
        const tx = db.transaction('farmers', 'readwrite');
        const store = tx.objectStore('farmers');
        const cursorRequest = store.index('scope').openCursor(session.scope);
        cursorRequest.onsuccess = () => {
            const cursor = cursorRequest.result;
            if (cursor) { cursor.delete(); cursor.continue(); }
            else {
                for (const row of encryptedRows) store.put(row);
            }
        };
        await new Promise((resolve, reject) => {
            tx.oncomplete = () => resolve(); tx.onerror = () => reject(tx.error); tx.onabort = () => reject(tx.error);
        });
    }

    async function cachedFarmers(session, collectionDate) {
        if (!session) return [];
        const rows = await allByIndex('farmers', 'scope', session.scope);
        const now = Date.now();
        const active = [];
        for (const row of rows) {
            if (row.expiresAt <= now) await remove('farmers', row.key);
            else if (!collectionDate || row.collectionDate === collectionDate) {
                try { active.push(await decryptData(row.encryptedData)); } catch { await remove('farmers', row.key); }
            }
        }
        return active;
    }

    async function refreshFarmerCache(session, collectionDate) {
        if (!session || !navigator.onLine) return;
        try {
            const url = `/MilkCollections/OfflineFarmers?take=5000${collectionDate ? `&collectionDate=${encodeURIComponent(collectionDate)}` : ''}`;
            const response = await fetch(url, { credentials: 'same-origin', headers: { Accept: 'application/json' } });
            if (response.ok) await saveFarmerCache(session, await response.json(), collectionDate || null);
        } catch { }
    }

    async function entriesFor(session) {
        if (!session) return [];
        const rows = await allByIndex('entries', 'scope', session.scope);
        const result = [];
        for (const row of rows) {
            try {
                const data = row.encryptedData ? await decryptData(row.encryptedData) : row;
                const entry = { ...data, key: row.key, scope: row.scope };
                if (!row.encryptedData) await updateEntry(entry, {});
                result.push(entry);
            } catch {
                result.push({ key: row.key, scope: row.scope, clientEntryId: row.key.split(':').at(-1),
                    payload: {}, status: 'unreadable', message: 'Encrypted record could not be opened; it has been preserved on this device.',
                    createdAt: 0, retryCount: 0, unreadable: true });
            }
        }
        return result.sort((a, b) => b.createdAt - a.createdAt);
    }

    async function saveEntry(session, payload) {
        const entry = {
            clientEntryId: payload.clientEntryId,
            payload,
            status: 'pending',
            message: 'Waiting to sync',
            createdAt: Date.now(),
            retryCount: 0
        };
        const stored = { key: `${session.scope}:${payload.clientEntryId}`, scope: session.scope,
            encryptedData: await encryptData(entry) };
        await put('entries', stored);
        return { ...entry, key: stored.key, scope: session.scope };
    }

    async function updateEntry(entry, changes) {
        const data = { ...entry, ...changes };
        delete data.key; delete data.scope;
        await put('entries', { key: entry.key, scope: entry.scope, encryptedData: await encryptData(data) });
    }

    async function syncEntries(session, selectedEntries) {
        if (!session || !navigator.onLine) return { synced: 0, offline: true };
        let token = session.requestToken;
        try {
            const refreshed = await getSession(null, true);
            if (refreshed?.scope === session.scope) { session = refreshed; token = refreshed.requestToken; }
            if (!token) throw new Error('Sign in online to get a fresh sync token.');
            let synced = 0;
            for (let start = 0; start < selectedEntries.length; start += 100) {
                const batch = selectedEntries.slice(start, start + 100);
                for (const entry of batch) await updateEntry(entry, { status: 'syncing', message: 'Sending to dairy server…' });
                const response = await fetch('/MilkCollections/Sync', {
                    method: 'POST', credentials: 'same-origin',
                    headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token, Accept: 'application/json' },
                    body: JSON.stringify({ entries: batch.map(entry => entry.payload) })
                });
                if (response.status === 401 || response.status === 403 || response.redirected)
                    throw new Error('Sign in again with the same account before syncing these entries.');
                const body = await response.json().catch(() => null);
                if (!response.ok || !body?.results) throw new Error(body?.message || 'The server could not process this batch.');
                const outcomes = new Map(body.results.map(result => [result.clientEntryId.toLowerCase(), result]));
                for (const entry of batch) {
                    const outcome = outcomes.get(entry.clientEntryId.toLowerCase());
                    if (!outcome) {
                        await updateEntry(entry, { status: 'failed', message: 'No result returned for this entry.', retryCount: entry.retryCount + 1 });
                        continue;
                    }
                    const stateKey = String(outcome.outcome).toLowerCase();
                    const states = { accepted: 'synced', alreadyprocessed: 'synced', requiresreview: 'requiresReview', conflict: 'conflict', rejected: 'rejected' };
                    const syncedSuccessfully = ['accepted', 'alreadyprocessed', 'requiresreview'].includes(stateKey);
                    const storedPayload = syncedSuccessfully ? {
                        ...entry.payload, latitude: null, longitude: null, locationAccuracyMeters: null,
                        locationCapturedAtUtc: null
                    } : entry.payload;
                    await updateEntry(entry, {
                        status: states[stateKey] || 'failed', message: outcome.message || stateKey, payload: storedPayload,
                        collectionId: outcome.collectionId, serverReceivedAtUtc: outcome.serverReceivedAtUtc,
                        rowVersion: outcome.rowVersion, retryCount: entry.retryCount + 1
                    });
                    if (['accepted', 'alreadyprocessed', 'requiresreview'].includes(stateKey)) synced++;
                }
            }
            return { synced, offline: false };
        } catch (error) {
            for (const entry of selectedEntries) await updateEntry(entry, { status: 'pending', message: error.message || 'Sync will retry when the connection is available.' });
            return { synced: 0, error: error.message || 'Sync failed.' };
        }
    }

    async function clearUserCache(session) {
        if (!session) return;
        const db = await openDatabase();
        const tx = db.transaction(['farmers', 'meta'], 'readwrite');
        const farmerStore = tx.objectStore('farmers');
        const cursorRequest = farmerStore.index('scope').openCursor(session.scope);
        cursorRequest.onsuccess = () => {
            const cursor = cursorRequest.result;
            if (cursor) { cursor.delete(); cursor.continue(); }
        };
        const meta = tx.objectStore('meta');
        const active = await requestResult(meta.get('active-session'));
        if (active?.value?.scope === session.scope) meta.delete('active-session');
        await new Promise((resolve, reject) => { tx.oncomplete = () => resolve(); tx.onerror = () => reject(tx.error); });
    }

    async function discardEntry(entry) { await remove('entries', entry.key); }

    window.DairyOffline = { getSession, saveFarmerCache, cachedFarmers, refreshFarmerCache, entriesFor, saveEntry, updateEntry, syncEntries, clearUserCache, discardEntry };
})();
