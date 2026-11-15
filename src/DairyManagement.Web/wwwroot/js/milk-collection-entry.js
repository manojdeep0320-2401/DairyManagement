(() => {
    'use strict';
    const form = document.getElementById('milk-entry-form');
    if (!form || !window.DairyOffline) return;

    const context = document.getElementById('milk-offline-context');
    const search = document.getElementById('farmer-search');
    const farmerId = document.getElementById('farmer-id');
    const results = document.getElementById('farmer-results');
    const selected = document.getElementById('farmer-selected');
    const animalSource = form.querySelector('[name="AnimalSourceStatus"]');
    const animalPanel = document.getElementById('animal-allocation-panel');
    const animalRows = document.getElementById('animal-contribution-rows');
    const status = document.getElementById('milk-sync-message');
    const network = document.getElementById('milk-network-status');
    const captureButton = document.getElementById('capture-gps');
    let session = null;
    let timer;
    let sending = false;

    function showMessage(message, kind = 'info') {
        if (!status) return;
        status.className = `alert alert-${kind} mt-3 mb-0`;
        status.textContent = message;
        status.hidden = false;
    }

    function updateNetwork() {
        if (network) network.textContent = navigator.onLine ? 'Online' : 'Offline · entries save on this device';
    }

    async function updatePendingCount() {
        const label = document.getElementById('milk-pending-count');
        if (!label || !session) return;
        const entries = await DairyOffline.entriesFor(session);
        const count = entries.filter(entry => !['synced', 'requiresReview'].includes(entry.status)).length;
        label.textContent = count ? `${count} collection(s) on this device need sync or review.` : 'No unsynced collections on this device.';
    }

    function displayFarmers(farmers, emptyMessage) {
        results.replaceChildren();
        for (const farmer of farmers) {
            const button = document.createElement('button');
            button.type = 'button'; button.className = 'list-group-item list-group-item-action';
            button.textContent = `${farmer.farmerCode} · ${farmer.fullName} · ${farmer.mobileNumber} · ${farmer.village}`;
            button.addEventListener('click', () => {
                farmerId.value = farmer.id;
                farmerId.dispatchEvent(new Event('change'));
                search.value = `${farmer.farmerCode} · ${farmer.fullName}`;
                selected.textContent = `Selected ${farmer.fullName} from ${farmer.village}`;
                results.style.display = 'none';
            });
            results.append(button);
        }
        if (farmers.length === 0) {
            const empty = document.createElement('div'); empty.className = 'list-group-item text-muted';
            empty.textContent = emptyMessage; results.append(empty);
        }
        results.style.display = 'block';
    }

    async function searchOffline(term) {
        const date = form.querySelector('[name="CollectionDate"]')?.value;
        const rows = await DairyOffline.cachedFarmers(session, date);
        const normalized = term.toLocaleLowerCase();
        return rows.filter(row => [row.farmerCode, row.fullName, row.mobileNumber].some(value => value.toLocaleLowerCase().includes(normalized))).slice(0, 15);
    }

    search?.addEventListener('input', () => {
        farmerId.value = ''; selected.textContent = ''; clearTimeout(timer);
        const term = search.value.trim();
        if (term.length < 2) { results.replaceChildren(); results.style.display = 'none'; return; }
        timer = setTimeout(async () => {
            try {
                if (!navigator.onLine) throw new Error('offline');
                const lookup = context?.dataset.lookupUrl || '/MilkCollections/FarmerLookup';
                const date = form.querySelector('[name="CollectionDate"]')?.value;
                const response = await fetch(`${lookup}?term=${encodeURIComponent(term)}&collectionDate=${encodeURIComponent(date || '')}`, { credentials: 'same-origin', headers: { Accept: 'application/json' } });
                if (!response.ok) throw new Error('lookup');
                displayFarmers(await response.json(), 'No active farmer found.');
            } catch {
                const cached = await searchOffline(term);
                displayFarmers(cached, cached.length ? 'No matching cached farmer.' : 'No offline farmer list is available. Connect while signed in to refresh it.');
            }
        }, 180);
    });

    async function refreshAnimalChoices() {
        if (!animalRows) return;
        const url = context?.dataset.animalChoicesUrl;
        if (!farmerId?.value || !url) {
            animalRows.querySelectorAll('select.animal-contribution-id').forEach(select => { select.replaceChildren(new Option('Choose active animal', '')); });
            return;
        }
        try {
            const response = await fetch(`${url}?farmerId=${encodeURIComponent(farmerId.value)}`, { credentials: 'same-origin', headers: { Accept: 'application/json' } });
            if (!response.ok) throw new Error('Could not load animals for this farmer.');
            const animals = await response.json();
            animalRows.querySelectorAll('select.animal-contribution-id').forEach(select => {
                const prior = select.value;
                select.replaceChildren(new Option('Choose active animal', ''));
                for (const animal of animals) select.add(new Option(`${animal.species} · ${animal.animalTagNumber}`, animal.id));
                if (animals.some(animal => animal.id === prior)) select.value = prior;
            });
        } catch {
            animalRows.querySelectorAll('select.animal-contribution-id').forEach(select => { select.replaceChildren(new Option('Animal list unavailable', '')); });
        }
    }

    function updateAllocationPanel() {
        if (animalPanel) animalPanel.hidden = animalSource?.value !== '1';
    }
    farmerId?.addEventListener('change', refreshAnimalChoices);
    animalSource?.addEventListener('change', updateAllocationPanel);
    updateAllocationPanel();
    document.getElementById('add-animal-contribution')?.addEventListener('click', () => {
        if (!animalRows) return;
        const first = animalRows.querySelector('[data-animal-contribution-row]');
        if (!first) return;
        const index = animalRows.querySelectorAll('[data-animal-contribution-row]').length;
        const row = first.cloneNode(true);
        row.querySelectorAll('[name]').forEach(input => {
            input.name = input.name.replace(/AnimalContributions\[\d+\]/, `AnimalContributions[${index}]`);
            input.value = '';
        });
        row.querySelectorAll('select').forEach(select => { select.replaceChildren(new Option('Choose active animal', '')); });
        animalRows.append(row);
        refreshAnimalChoices();
    });
    animalRows?.addEventListener('click', event => {
        if (!event.target.closest('.remove-animal-contribution')) return;
        const rows = animalRows.querySelectorAll('[data-animal-contribution-row]');
        if (rows.length <= 1) {
            const row = rows[0];
            row?.querySelectorAll('input').forEach(input => { input.value = ''; });
            row?.querySelectorAll('select').forEach(select => { select.value = ''; });
            return;
        }
        event.target.closest('[data-animal-contribution-row]').remove();
        animalRows.querySelectorAll('[data-animal-contribution-row]').forEach((row, index) => row.querySelectorAll('[name]').forEach(input => {
            input.name = input.name.replace(/AnimalContributions\[\d+\]/, `AnimalContributions[${index}]`);
        }));
    });

    document.addEventListener('click', event => {
        if (results && !results.contains(event.target) && event.target !== search) results.style.display = 'none';
    });

    captureButton?.addEventListener('click', () => {
        if (!context?.dataset.gpsRetention) {
            showMessage('The dairy has not set how long GPS data is kept. You can save milk without location; ask the Owner to configure GPS retention before capturing.', 'warning');
            return;
        }
        if (!navigator.geolocation) { document.getElementById('LocationCaptureStatus').value = '4'; showMessage('This browser does not provide location access.', 'warning'); return; }
        if (!window.isSecureContext) { document.getElementById('LocationCaptureStatus').value = '4'; showMessage('GPS requires a secure HTTPS page.', 'warning'); return; }
        document.getElementById('Latitude').value = '';
        document.getElementById('Longitude').value = '';
        document.getElementById('LocationAccuracyMeters').value = '';
        document.getElementById('LocationCapturedAtUtc').value = '';
        document.getElementById('LocationCaptureStatus').value = '1';
        captureButton.disabled = true; captureButton.textContent = 'Requesting location…';
        navigator.geolocation.getCurrentPosition(position => {
            document.getElementById('Latitude').value = position.coords.latitude.toString();
            document.getElementById('Longitude').value = position.coords.longitude.toString();
            document.getElementById('LocationAccuracyMeters').value = position.coords.accuracy.toString();
            document.getElementById('LocationCapturedAtUtc').value = new Date(position.timestamp).toISOString();
            const maxAccuracy = Number(context?.dataset.maxGpsAccuracy);
            if (Number.isFinite(maxAccuracy) && maxAccuracy > 0 && position.coords.accuracy > maxAccuracy) {
                document.getElementById('LocationCaptureStatus').value = '5';
                document.getElementById('gps-status').textContent = `Location accuracy (±${Math.round(position.coords.accuracy)} m) is outside this dairy's limit.`;
                captureButton.disabled = false; captureButton.textContent = 'Capture location again';
                return;
            }
            document.getElementById('LocationCaptureStatus').value = '2';
            document.getElementById('gps-status').textContent = `Location captured (±${Math.round(position.coords.accuracy)} m).`;
            captureButton.disabled = false; captureButton.textContent = 'Capture location again';
        }, error => {
            const denied = error.code === error.PERMISSION_DENIED;
            document.getElementById('LocationCaptureStatus').value = denied ? '3' : '4';
            document.getElementById('gps-status').textContent = denied
                ? 'Location permission was denied. You can still save the collection.'
                : 'Location is unavailable. You can still save the collection.';
            captureButton.disabled = false; captureButton.textContent = 'Capture location';
        }, { enableHighAccuracy: true, timeout: 12000, maximumAge: 0 });
    });

    form.querySelector('[name="CollectionDate"]')?.addEventListener('change', async event => {
        if (session && navigator.onLine) await DairyOffline.refreshFarmerCache(session, event.target.value);
        if (search?.value.trim().length >= 2) search.dispatchEvent(new Event('input'));
    });

    function readPayload() {
        const get = id => form.querySelector(`[name="${id}"]`)?.value ?? '';
        const number = id => { const value = get(id); return value === '' ? null : Number(value); };
        const entryId = get('ClientEntryId') || crypto.randomUUID();
        const now = new Date().toISOString();
        const clientCreated = get('ClientCreatedAtUtc') || now;
        form.querySelector('[name="ClientEntryId"]').value = entryId;
        form.querySelector('[name="ClientCreatedAtUtc"]').value = clientCreated;
        const deviceIdInput = form.querySelector('[name="DeviceId"]');
        if (deviceIdInput && !deviceIdInput.value) {
            let deviceId = localStorage.getItem('dairy-device-id');
            if (!deviceId) { deviceId = crypto.randomUUID(); localStorage.setItem('dairy-device-id', deviceId); }
            deviceIdInput.value = deviceId;
        }
        return {
            clientEntryId: entryId, farmerId: get('FarmerId'), collectionDate: get('CollectionDate'),
            shiftType: Number(get('ShiftType')), milkType: Number(get('MilkType')),
            quantityLitres: number('QuantityLitres'), fatPercentage: number('FatPercentage'), snfPercentage: number('SNFPercentage'),
            collectorId: get('CollectorId') || null, routeId: get('RouteId') || null,
            latitude: number('Latitude'), longitude: number('Longitude'), locationAccuracyMeters: number('LocationAccuracyMeters'),
            locationCapturedAtUtc: get('LocationCapturedAtUtc') || null, deviceId: get('DeviceId') || null,
            clientCreatedAtUtc: clientCreated,
            locationCaptureStatus: number('LocationCaptureStatus') || 1,
            gpsPolicyRevision: number('GpsPolicyRevision'),
            animalSourceStatus: number('AnimalSourceStatus') || 3
            , animalAllocationComplete: get('AnimalAllocationComplete') === 'true'
            , animalContributions: [...form.querySelectorAll('[data-animal-contribution-row]')].map(row => ({
                animalId: row.querySelector('[name$=".AnimalId"]')?.value || null,
                quantityLitres: Number(row.querySelector('[name$=".QuantityLitres"]')?.value || 0)
            })).filter(row => row.animalId && row.quantityLitres > 0)
        };
    }

    async function syncPending() {
        if (!session || !navigator.onLine) return;
        const entries = await DairyOffline.entriesFor(session);
        const pending = entries.filter(entry => entry.status === 'pending');
        if (pending.length) {
            const result = await DairyOffline.syncEntries(session, pending);
            if (result.error) showMessage(result.error, 'warning');
            else if (result.synced) showMessage(`${result.synced} queued collection(s) synchronized.`, 'success');
        }
        await updatePendingCount();
    }

    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (sending) return;
        if (!form.reportValidity()) return;
        if (!session) { showMessage('The user session could not be identified. Open this page while signed in.', 'danger'); return; }
        if (!farmerId.value) { showMessage('Choose a farmer from the search results or offline cache.', 'warning'); search?.focus(); return; }
        const policy = context?.dataset.gpsPolicy || 'Optional';
        const locationStatus = Number(form.querySelector('[name="LocationCaptureStatus"]')?.value || 1);
        const hasGps = Boolean(form.querySelector('[name="Latitude"]')?.value && form.querySelector('[name="Longitude"]')?.value);
        if (policy === 'Strict' && (!hasGps || locationStatus !== 2)) {
            showMessage('This dairy requires an acceptable GPS fix before saving. Capture the location and try again.', 'warning');
            return;
        }
        if (policy === 'RequireWhenAvailable' && !hasGps && ![3, 4, 5].includes(locationStatus)) {
            showMessage('Capture GPS or tap the location button and record why a fix is unavailable.', 'warning');
            return;
        }
        sending = true;
        const button = document.getElementById('save-milk-entry');
        button.disabled = true; button.textContent = 'Saving on this device…';
        try {
            const payload = readPayload();
            const saved = await DairyOffline.saveEntry(session, payload);
            await updatePendingCount();
            if (!navigator.onLine) {
                showMessage('Saved on this device. It will sync when you are online and signed in again.', 'warning');
                form.querySelector('[name="ClientEntryId"]').value = crypto.randomUUID();
                form.querySelector('[name="ClientCreatedAtUtc"]').value = '';
                if (window.matchMedia('(max-width: 767px)').matches) window.scrollTo({ top: 0, behavior: 'smooth' });
                return;
            }
            showMessage('Saved locally; sending to the dairy server…', 'info');
            const result = await DairyOffline.syncEntries(session, [saved]);
            await updatePendingCount();
            const updated = (await DairyOffline.entriesFor(session)).find(item => item.clientEntryId === payload.clientEntryId);
            if (updated?.collectionId && ['synced', 'requiresReview'].includes(updated.status)) {
                window.location.assign(`${context.dataset.detailsUrl}/${updated.collectionId}`);
                return;
            }
            showMessage(updated?.message || result.error || 'Saved on this device and waiting for sync.', updated?.status === 'conflict' ? 'danger' : 'warning');
            form.querySelector('[name="ClientEntryId"]').value = crypto.randomUUID();
            form.querySelector('[name="ClientCreatedAtUtc"]').value = '';
        } catch (error) {
            showMessage(`Could not save offline entry: ${error.message}`, 'danger');
        } finally {
            sending = false; button.disabled = false; button.textContent = 'Save collection';
        }
    });

    async function start() {
        updateNetwork();
        try {
            session = await DairyOffline.getSession(context, true);
            if (session) {
                const date = form.querySelector('[name="CollectionDate"]')?.value;
                await DairyOffline.refreshFarmerCache(session, date);
                const farmers = await DairyOffline.cachedFarmers(session, date);
                const cached = document.getElementById('offline-farmer-count');
                if (cached) cached.textContent = farmers.length ? `${farmers.length} authorized farmer(s) cached for offline use.` : 'No farmer list cached yet; connect to load it.';
                await syncPending();
                await updatePendingCount();
            }
        } catch { showMessage('Offline storage is unavailable in this browser.', 'warning'); }
        window.addEventListener('online', async () => { updateNetwork(); await syncPending(); });
        window.addEventListener('offline', updateNetwork);
        setInterval(syncPending, 60000);
    }
    start();
})();
