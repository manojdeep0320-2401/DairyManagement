(() => {
    const root = document.getElementById('report-center');
    if (!root) return;
    const form = document.getElementById('report-filters');
    const kindSelect = document.getElementById('report-kind');
    const body = document.getElementById('report-body');
    const head = document.getElementById('report-head');
    const errorBox = document.getElementById('report-error');
    const status = document.getElementById('report-status');
    const count = document.getElementById('report-count');
    const pageLabel = document.getElementById('report-page');
    const previous = document.getElementById('report-prev');
    const next = document.getElementById('report-next');
    const exportBar = document.getElementById('report-exports');
    let page = 1;
    let totalPages = 1;
    let controller = null;
    const titles = {
        collections: 'Milk collections', daily: 'Daily collection entries', farmers: 'Farmer-wise collection report',
        collectors: 'Collector performance', routes: 'Route performance', villages: 'Village collection report',
        quality: 'Milk quality tests and decisions', 'quality-farmers': 'Quality history by farmer',
        'quality-collectors': 'Quality trend by collector', 'pending-pricing': 'Pending pricing',
        'sync-exceptions': 'Offline sync exceptions', payments: 'Payment method report',
        outstanding: 'Outstanding farmer balances', settlements: 'Settlement cycle report',
        'advance-outstanding': 'Farmer advance outstanding principal',
        'advance-recovery': 'Farmer advance recovery transactions'
    };
    const labels = {
        collectionDate: 'Date', cycleStartDate: 'Cycle start', cycleEndDate: 'Cycle end',
        farmerCode: 'Farmer code', farmerName: 'Farmer', collectorCode: 'Collector code', collectorName: 'Collector',
        routeName: 'Route', village: 'Village', milkType: 'Milk type', shiftType: 'Shift', quantityLitres: 'Litres',
        totalMilkLitres: 'Litres', cowMilkLitres: 'Cow litres', buffaloMilkLitres: 'Buffalo litres',
        weightedAverageFat: 'Weighted Fat %', weightedAverageSNF: 'Weighted SNF %',
        pricedPurchaseValue: 'Priced value INR', totalAmount: 'Amount INR', payableAmount: 'Payable INR',
        ledgerBalance: 'Ledger balance INR', netPayable: 'Net payable INR', netRecordedPayments: 'Recorded payments INR',
        outstandingAmount: 'Outstanding INR', collectionCount: 'Entries', uniqueFarmerCount: 'Farmers',
        uniqueCollectionDays: 'Collection days', pendingPricingCount: 'Pending pricing',
        requiresReviewCount: 'Review', syncConflictCount: 'Conflicts', pendingSyncCount: 'Pending sync',
        pricingStatus: 'Pricing', collectionStatus: 'Collection status', syncStatus: 'Sync status',
        paymentMethod: 'Method', paymentCount: 'Payments', netRecordedAmount: 'Net recorded INR',
        grossMilkEarnings: 'Gross milk earnings INR', approvedAddenda: 'Approved addenda INR',
        isActive: 'Active', status: 'Status', fatPercentage: 'Fat %', snfPercentage: 'SNF %',
        ratePerLitre: 'Rate per litre', farmerId: 'Farmer ID', settlementId: 'Settlement ID',
        advanceNumber: 'Advance number', advanceTypeCode: 'Advance type', requestedAmount: 'Requested INR',
        approvedAmount: 'Approved INR', totalDisbursed: 'Disbursed INR', totalRecovered: 'Recovered INR',
        recoveryDate: 'Recovery date', source: 'Recovery source', amount: 'Signed amount INR',
        outstandingAmount: 'Outstanding principal INR', sampleCount: 'Samples', testAttemptCount: 'Test attempts',
        positiveAdulterationTestCount: 'Positive adulteration assays',
        acceptedQuantityLitres: 'Accepted L', rejectedQuantityLitres: 'Rejected L', heldQuantityLitres: 'Held L',
        acceptedTestWeightedFat: 'Accepted test weighted Fat %', acceptedTestWeightedSNF: 'Accepted test weighted SNF %',
        testedCollectionCount: 'Tested collections', testedMilkQuantityLitres: 'Tested milk L',
        qualityAcceptanceRatePercent: 'Acceptance %', retestAttemptCount: 'Retest attempts',
        retestRequestCount: 'Retest requests', pendingQualityReviewCount: 'Pending quality review',
        farmerId: 'Farmer ID', farmerName: 'Farmer', collectorId: 'Collector ID', collectorName: 'Collector',
        decidedCollectionCount: 'Decided collections', adulterationResult: 'Adulteration result'
    };

    function queryUrl(kind, pageNumber) {
        const url = new URL(root.dataset.dataUrl, window.location.href);
        url.searchParams.set('kind', kind);
        url.searchParams.set('page', String(pageNumber));
        url.searchParams.set('pageSize', '25');
        for (const [key, value] of new FormData(form))
            if (typeof value === 'string' && value.trim()) url.searchParams.set(key, value.trim());
        return url;
    }

    function normalize(response, kind) {
        if (response?.items) return { rows: response.items, total: response.totalCount ?? response.items.length, page: response.page ?? 1, pageSize: response.pageSize ?? 25, summary: null };
        if (kind === 'quality') {
            const rows = response?.byMilkType || [];
            const assays = (response?.adulterationOutcomes || []).filter(x => x.assayCount > 0)
                .map(x => `${x.testType} ${x.result}:${x.assayCount}`).join(', ');
            return { rows, total: rows.length, page: 1, pageSize: rows.length, summary: `Collection inputs ${response.weightedAverageFat ?? '—'}% Fat / ${response.weightedAverageSNF ?? '—'}% SNF · ${response.quantityLitres ?? 0} L · ${response.sampleCount ?? 0} samples / ${response.testAttemptCount ?? 0} attempts · tested collections ${response.testedCollectionCount ?? 0} / ${response.testedMilkQuantityLitres ?? 0} L · accepted ${response.acceptedQuantityLitres ?? 0} L · rejected ${response.rejectedQuantityLitres ?? 0} L · held ${response.heldQuantityLitres ?? 0} L · acceptance ${response.qualityAcceptanceRatePercent ?? '—'}% · retests ${response.retestAttemptCount ?? 0} (${response.retestRequestCount ?? 0} requests) · pending reviews ${response.pendingQualityReviewCount ?? 0} · accepted-test weighted Fat/SNF ${response.acceptedTestWeightedFat ?? '—'}% / ${response.acceptedTestWeightedSNF ?? '—'}% · adulteration ${assays || 'none'}` };
        }
        if (kind === 'payments') {
            const rows = response?.byMethod || [];
            return { rows, total: rows.length, page: 1, pageSize: rows.length, summary: `Net recorded payments ${response.netRecordedPayments ?? 0} INR` };
        }
        return { rows: [], total: 0, page: 1, pageSize: 25, summary: null };
    }

    function displayValue(key, value) {
        if (value === null || value === undefined || value === '') return '—';
        if (key === 'milkType') return Number(value) === 1 ? 'Cow' : Number(value) === 2 ? 'Buffalo' : value;
        if (key === 'shiftType') return Number(value) === 1 ? 'Morning' : Number(value) === 2 ? 'Evening' : value;
        if (typeof value === 'boolean') return value ? 'Yes' : 'No';
        if (typeof value === 'number') return new Intl.NumberFormat(undefined, { maximumFractionDigits: 3 }).format(value);
        if (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}T/.test(value)) return new Date(value).toLocaleString();
        return String(value);
    }

    function render(rows, kind) {
        body.replaceChildren();
        if (!rows?.length) {
            head.innerHTML = '<tr><th>Report results</th></tr>';
            const tr = document.createElement('tr');
            const td = document.createElement('td');
            td.colSpan = 1; td.className = 'empty-table'; td.textContent = 'No records match the selected filters.';
            tr.append(td); body.append(tr); return;
        }
        const keys = Object.keys(rows[0]);
        head.replaceChildren();
        const headerRow = document.createElement('tr');
        for (const key of keys) {
            const th = document.createElement('th');
            th.textContent = labels[key] || key.replace(/([A-Z])/g, ' $1').replace(/^./, letter => letter.toUpperCase());
            headerRow.append(th);
        }
        head.append(headerRow);
        for (const item of rows) {
            const tr = document.createElement('tr');
            for (const key of keys) {
                const td = document.createElement('td');
                let value = item[key];
                if (key === 'status' && kind === 'advance-outstanding') value = ({ 1: 'Draft', 2: 'Submitted', 3: 'Approved', 4: 'Partially disbursed', 5: 'Disbursed', 6: 'Partially recovered', 7: 'Recovered', 8: 'Rejected', 9: 'Cancelled' })[Number(value)] || value;
                if (key === 'source' && kind === 'advance-recovery') value = ({ 1: 'Settlement deduction', 2: 'Manual repayment', 3: 'Reversal' })[Number(value)] || value;
                td.textContent = displayValue(key, value);
                tr.append(td);
            }
            body.append(tr);
        }
    }

    async function load() {
        const kind = kindSelect.value;
        if (controller) controller.abort();
        controller = new AbortController();
        const current = controller;
        status.textContent = 'Loading report…';
        errorBox.classList.add('d-none');
        document.getElementById('report-title').textContent = titles[kind] || 'Report';
        try {
            const response = await fetch(queryUrl(kind, page), { signal: current.signal, headers: { Accept: 'application/json' }, cache: 'no-store' });
            const result = await response.json().catch(() => null);
            if (!response.ok) throw new Error(result?.message || `Report request failed (${response.status}).`);
            if (current !== controller || current.signal.aborted) return;
            const normalized = normalize(result, kind);
            render(normalized.rows, kind);
            const summary = normalized.summary ? ` · ${normalized.summary}` : '';
            status.textContent = `${(titles[kind] || 'Report')} loaded${summary}`;
            count.textContent = `${Number(normalized.total).toLocaleString()} records`;
            totalPages = Math.max(1, Math.ceil(normalized.total / Math.max(normalized.pageSize, 1)));
            pageLabel.textContent = totalPages === 1 ? 'Page 1' : `Page ${page} of ${totalPages}`;
            previous.disabled = page <= 1 || totalPages === 1;
            next.disabled = page >= totalPages || totalPages === 1;
            if (exportBar) for (const button of exportBar.querySelectorAll('[data-format]')) button.disabled = false;
        } catch (error) {
            if (error.name === 'AbortError') return;
            errorBox.textContent = error.message || 'Unable to load this report.';
            errorBox.classList.remove('d-none');
            status.textContent = 'Report unavailable.';
            render([], kind);
        }
    }

    async function exportReport(format) {
        const url = new URL(root.dataset.exportUrl, window.location.href);
        url.searchParams.set('report', kindSelect.value);
        url.searchParams.set('format', format);
        for (const [key, value] of new FormData(form))
            if (typeof value === 'string' && value.trim()) url.searchParams.set(key, value.trim());
        window.location.assign(url);
    }

    form.addEventListener('submit', event => { event.preventDefault(); page = 1; load(); });
    kindSelect.addEventListener('change', () => { page = 1; load(); });
    document.getElementById('report-reload').addEventListener('click', load);
    previous.addEventListener('click', () => { if (page > 1) { page--; load(); } });
    next.addEventListener('click', () => { if (page < totalPages) { page++; load(); } });
    if (exportBar) exportBar.addEventListener('click', event => {
        const button = event.target.closest('[data-format]');
        if (button && !button.disabled) exportReport(button.dataset.format);
    });
    load();
})();
