(() => {
    const root = document.getElementById('analytics-dashboard');
    if (!root) return;

    const form = document.getElementById('dashboard-filters');
    const button = document.getElementById('dashboard-refresh');
    const status = document.getElementById('dashboard-status');
    const errorBox = document.getElementById('dashboard-error');
    const collectorRows = document.getElementById('collector-performance-rows');
    const number = new Intl.NumberFormat(undefined, { maximumFractionDigits: 2 });
    const litres = new Intl.NumberFormat(undefined, { minimumFractionDigits: 3, maximumFractionDigits: 3 });
    const money = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 2 });
    const themeColor = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    const chartColors = {
        primary: themeColor('--color-primary') || '#8b5cf6',
        blue: themeColor('--color-info') || '#3b82f6',
        amber: themeColor('--color-warning') || '#f59e0b',
        grid: '#eeeaf5'
    };
    let request = null;
    let refreshQueued = false;
    let isLeaving = false;
    let requestVersion = 0;
    let pollTimer = null;
    let charts = {};
    let filterRevision = 0;

    function buildUrl() {
        const url = new URL(root.dataset.refreshUrl, window.location.href);
        for (const [key, value] of new FormData(form)) {
            if (typeof value === 'string' && value.trim()) url.searchParams.set(key, value.trim());
        }
        return url;
    }

    function setLoading(loading) {
        button.disabled = loading;
        button.setAttribute('aria-busy', String(loading));
        button.innerHTML = loading ? '<span class="analytics-spinner" aria-hidden="true"></span> Updating…' : '<span aria-hidden="true">↻</span> Refresh';
        root.classList.toggle('is-refreshing', loading);
    }

    function setValue(name, value) {
        const target = root.querySelector(`[data-kpi="${name}"]`);
        if (target) target.textContent = value;
    }

    function updateMetrics(data) {
        const today = data.summary.today;
        const quality = data.quality || {};
        setValue('today-total', `${litres.format(today.totalMilkLitres)} L`);
        setValue('today-count', `${number.format(today.collectionCount)} collection entries`);
        setValue('cow', `${litres.format(today.cowMilkLitres)} L`);
        setValue('buffalo', `${litres.format(today.buffaloMilkLitres)} L`);
        setValue('farmers', number.format(today.uniqueFarmerCount));
        setValue('collectors', data.summary.activeCollectorProfiles == null ? '—' : number.format(data.summary.activeCollectorProfiles));
        setValue('fat', today.weightedAverageFat == null ? '—' : `${number.format(today.weightedAverageFat)}%`);
        setValue('snf', today.weightedAverageSnf == null ? '—' : `${number.format(today.weightedAverageSnf)}%`);
        setValue('purchase', money.format(today.pricedPurchaseValue));
        setValue('pending-pricing', number.format(today.pendingPricingCount));
        setValue('exceptions', number.format(today.syncConflictCount + today.pendingSyncCount + today.requiresReviewCount + today.pricingReviewCount));
        const payable = root.querySelector('[data-kpi="payable"]');
        if (payable) payable.textContent = data.summary.financialPosition
            ? money.format(data.summary.financialPosition.payableToFarmers) : 'Restricted';
        const incomplete = root.querySelector('[data-kpi="purchase"]')?.closest('.analytics-kpi')?.querySelector('small');
        if (incomplete) incomplete.textContent = today.hasIncompletePricing
            ? 'Incomplete: pending or review pricing exists' : 'Priced collections only';
        const qualitySet = (name, value) => {
            const target = root.querySelector(`[data-quality="${name}"]`);
            if (target) target.textContent = value;
        };
        qualitySet('tests', `${number.format(quality.sampleCount || 0)} / ${number.format(quality.testAttemptCount || 0)}`);
        qualitySet('tested-collections', number.format(quality.testedCollectionCount || 0));
        qualitySet('tested-litres', litres.format(quality.testedMilkQuantityLitres || 0));
        qualitySet('accepted', litres.format(quality.acceptedQuantityLitres || 0));
        qualitySet('rejected', litres.format(quality.rejectedQuantityLitres || 0));
        qualitySet('held', `${litres.format(quality.heldQuantityLitres || 0)} L`);
        qualitySet('acceptance', quality.qualityAcceptanceRatePercent == null ? '—%' : `${number.format(quality.qualityAcceptanceRatePercent)}%`);
        qualitySet('fat', quality.acceptedTestWeightedFat == null ? '—' : number.format(quality.acceptedTestWeightedFat));
        qualitySet('snf', quality.acceptedTestWeightedSnf == null ? '—' : number.format(quality.acceptedTestWeightedSnf));
        qualitySet('retests', number.format(quality.retestAttemptCount || 0));
        qualitySet('pending', number.format(quality.pendingQualityReviewCount || 0));
    }

    function upsertChart(id, config) {
        const canvas = document.getElementById(id);
        if (!canvas || !window.Chart) return;
        if (charts[id]) {
            charts[id].data.labels = config.data.labels;
            charts[id].data.datasets = config.data.datasets;
            charts[id].options = config.options;
            charts[id].update('none');
        } else {
            charts[id] = new Chart(canvas, config);
        }
        const empty = canvas.parentElement.querySelector('.chart-empty');
        const hasRows = config.data.labels.length > 0 && config.data.datasets.some(set => set.data.some(value => Number(value) > 0));
        canvas.classList.toggle('d-none', !hasRows);
        if (empty) empty.classList.toggle('d-none', hasRows);
    }

    function updateCharts(data) {
        if (window.Chart) {
            Chart.defaults.color = '#667085';
            Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
        }
        const trend = data.trend || [];
        upsertChart('collection-trend-chart', {
            type: 'line',
            data: {
                labels: trend.map(x => x.date),
                datasets: [
                    { label: 'Total litres', data: trend.map(x => x.totalMilkLitres), borderColor: chartColors.primary, backgroundColor: 'rgba(139,92,246,.12)', fill: true, tension: .3 },
                    { label: 'Cow litres', data: trend.map(x => x.cowMilkLitres), borderColor: chartColors.blue, backgroundColor: 'transparent', tension: .3 },
                    { label: 'Buffalo litres', data: trend.map(x => x.buffaloMilkLitres), borderColor: chartColors.amber, backgroundColor: 'transparent', tension: .3 }
                ]
            },
            options: chartOptions('Litres')
        });
        const milkTypes = (data.milkTypes?.items || []).filter(x => x.totalMilkLitres > 0);
        upsertChart('milk-type-chart', {
            type: 'doughnut',
            data: { labels: milkTypes.map(x => x.milkType === 1 ? 'Cow' : 'Buffalo'), datasets: [{ data: milkTypes.map(x => x.totalMilkLitres), backgroundColor: [chartColors.blue, chartColors.amber], borderWidth: 0, hoverOffset: 5 }] },
            options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { position: 'bottom' }, tooltip: { callbacks: { label: item => `${item.label}: ${litres.format(item.raw)} L` } } } }
        });
        const routes = data.routePerformance?.items || [];
        upsertChart('route-performance-chart', {
            type: 'bar',
            data: { labels: routes.map(x => x.routeName), datasets: [{ label: 'Litres', data: routes.map(x => x.totalMilkLitres), backgroundColor: chartColors.primary, hoverBackgroundColor: '#7c3aed', borderRadius: 7, maxBarThickness: 34 }] },
            options: { ...chartOptions('Litres'), indexAxis: routes.length > 5 ? 'y' : 'x', plugins: { legend: { display: false }, tooltip: { callbacks: { label: item => `${litres.format(item.raw)} L` } } } }
        });
    }

    function chartOptions(axisTitle) {
        return {
            responsive: true,
            maintainAspectRatio: false,
            interaction: { intersect: false, mode: 'index' },
                plugins: { legend: { position: 'bottom', labels: { usePointStyle: true, boxWidth: 8, color: '#667085' } } },
            scales: {
                x: { grid: { display: false }, ticks: { maxTicksLimit: 8 } },
                y: { beginAtZero: true, title: { display: true, text: axisTitle, color: '#667085' }, grid: { color: chartColors.grid }, ticks: { color: '#778196' } }
            }
        };
    }

    function renderCollectors(items) {
        collectorRows.replaceChildren();
        if (!items?.length) {
            const row = document.createElement('tr');
            const cell = document.createElement('td');
            cell.colSpan = 7;
            cell.className = 'empty-table';
            cell.textContent = 'No collection entries match these filters.';
            row.append(cell); collectorRows.append(row); return;
        }
        for (const item of items) {
            const row = document.createElement('tr');
            const cells = [
                `${item.collectorCode} · ${item.collectorName}`,
                number.format(item.collectionCount), number.format(item.uniqueFarmerCount),
                `${litres.format(item.totalMilkLitres)} L`,
                item.weightedAverageFat == null ? '—' : `${number.format(item.weightedAverageFat)}%`,
                item.weightedAverageSnf == null ? '—' : `${number.format(item.weightedAverageSnf)}%`,
                number.format(item.requiresReviewCount + item.syncConflictCount + item.pendingSyncCount)
            ];
            for (const text of cells) { const cell = document.createElement('td'); cell.textContent = text; row.append(cell); }
            collectorRows.append(row);
        }
    }

    async function refresh() {
        if (document.hidden || isLeaving) return;
        if (request) {
            refreshQueued = true;
            return;
        }
        request = {};
        const current = request;
        const version = ++requestVersion;
        const revision = filterRevision;
        setLoading(true);
        errorBox.classList.add('d-none');
        status.textContent = 'Refreshing dashboard…';
        try {
            const response = await fetch(buildUrl(), { headers: { Accept: 'application/json' }, cache: 'no-store' });
            if (!response.ok) {
                const body = await response.json().catch(() => null);
                throw new Error(body?.message || `Dashboard refresh failed (${response.status}).`);
            }
            const data = await response.json();
            if (version !== requestVersion || revision !== filterRevision) return;
            updateMetrics(data);
            updateCharts(data);
            renderCollectors(data.collectorPerformance?.items || []);
            const refreshed = new Date(data.refreshedAtUtc);
            status.textContent = `Last successful refresh ${refreshed.toLocaleTimeString()}`;
        } catch (error) {
            if (!isLeaving && version === requestVersion) {
                errorBox.textContent = error.message || 'Unable to refresh dashboard. Try again.';
                errorBox.classList.remove('d-none');
                status.textContent = 'Refresh failed; showing the last successful data.';
            }
        } finally {
            if (request === current) request = null;
            if (version === requestVersion) setLoading(false);
            if (refreshQueued && !document.hidden && !isLeaving) {
                refreshQueued = false;
                refresh();
            }
        }
    }

    function startPolling() {
        window.clearInterval(pollTimer);
        if (!document.hidden) pollTimer = window.setInterval(refresh, Number(root.dataset.pollMs) || 60000);
    }

    function cancelStaleRequest() {
        filterRevision++;
        requestVersion++;
        if (request) {
            setLoading(false);
            status.textContent = 'Filters changed. Select Refresh to update the dashboard.';
        }
    }

    form.addEventListener('input', cancelStaleRequest);
    form.addEventListener('change', cancelStaleRequest);
    button.addEventListener('click', refresh);
    document.addEventListener('visibilitychange', () => {
        if (document.hidden) {
            window.clearInterval(pollTimer);
        } else {
            refresh();
            startPolling();
        }
    });
    window.addEventListener('pagehide', () => {
        isLeaving = true;
        window.clearInterval(pollTimer);
        for (const chart of Object.values(charts)) chart.destroy();
    }, { once: true });

    refresh();
    startPolling();
})();
