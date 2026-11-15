(() => {
    const shell = document.querySelector('.app-shell');
    if (!shell) return;

    const sidebar = document.querySelector('.sidebar');
    const toggle = document.getElementById('sidebar-toggle');
    const backdrop = document.getElementById('sidebar-backdrop');
    const search = document.getElementById('nav-search');
    const nav = document.getElementById('sidebar-navigation');
    const searchEmpty = document.getElementById('nav-search-empty');
    const storageKey = 'dairyflow.sidebar-collapsed';
    const mobileQuery = window.matchMedia('(max-width: 767.98px)');
    nav?.querySelectorAll('.side-link.active').forEach(link => link.setAttribute('aria-current', 'page'));

    function setMobileOpen(open) {
        shell.classList.toggle('mobile-nav-open', open);
        toggle?.setAttribute('aria-expanded', String(open));
        toggle?.setAttribute('aria-label', open ? 'Close navigation' : 'Open navigation');
        if (open) sidebar?.querySelector('a.side-link:not([hidden])')?.focus({ preventScroll: true });
        else if (sidebar?.contains(document.activeElement)) toggle?.focus({ preventScroll: true });
    }

    function setCollapsed(collapsed) {
        if (mobileQuery.matches) return;
        shell.dataset.sidebarCollapsed = String(collapsed);
        localStorage.setItem(storageKey, String(collapsed));
        toggle?.setAttribute('aria-expanded', String(!collapsed));
        toggle?.setAttribute('aria-label', collapsed ? 'Expand navigation' : 'Collapse navigation');
        sidebar?.querySelectorAll('.side-link').forEach(link => {
            if (!link.title) link.title = link.textContent.trim().replace(/\s+/g, ' ');
        });
    }

    setCollapsed(localStorage.getItem(storageKey) === 'true');
    toggle?.addEventListener('click', () => {
        if (mobileQuery.matches) setMobileOpen(!shell.classList.contains('mobile-nav-open'));
        else setCollapsed(shell.dataset.sidebarCollapsed !== 'true');
    });
    backdrop?.addEventListener('click', () => setMobileOpen(false));
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape') setMobileOpen(false);
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
            event.preventDefault();
            search?.closest('.nav-search')?.classList.add('search-open');
            search?.focus();
        }
        if (event.key === '/' && !['INPUT', 'TEXTAREA', 'SELECT'].includes(document.activeElement?.tagName)) {
            event.preventDefault();
            search?.closest('.nav-search')?.classList.add('search-open');
            search?.focus();
        }
    });
    mobileQuery.addEventListener('change', event => {
        setMobileOpen(false);
        if (!event.matches) setCollapsed(localStorage.getItem(storageKey) === 'true');
        else shell.dataset.sidebarCollapsed = 'false';
    });

    search?.addEventListener('input', () => {
        const term = search.value.trim().toLocaleLowerCase();
        nav?.querySelectorAll('.side-link').forEach(link => {
            link.hidden = !!term && !link.textContent.toLocaleLowerCase().includes(term);
        });
        nav?.querySelectorAll('.sidebar-label').forEach(label => {
            let next = label.nextElementSibling;
            let hasMatch = false;
            while (next && !next.classList.contains('sidebar-label')) {
                if (next.matches('.side-link') && !next.hidden) hasMatch = true;
                next = next.nextElementSibling;
            }
            label.hidden = !!term && !hasMatch;
        });
        const hasVisibleLink = !!nav?.querySelector('.side-link:not([hidden])');
        if (searchEmpty) searchEmpty.hidden = !term || hasVisibleLink;
    });
    search?.addEventListener('keydown', event => {
        if (event.key !== 'Enter') return;
        const match = nav?.querySelector('.side-link:not([hidden])');
        if (match) window.location.assign(match.href);
    });
    search?.closest('.nav-search')?.addEventListener('click', event => {
        if (mobileQuery.matches && !event.currentTarget.classList.contains('search-open')) {
            event.preventDefault();
            event.currentTarget.classList.add('search-open');
            search.focus();
        }
    });
    search?.addEventListener('blur', () => {
        if (!search.value) search.closest('.nav-search')?.classList.remove('search-open');
    });
    nav?.addEventListener('click', event => {
        if (mobileQuery.matches && event.target.closest('.side-link')) setMobileOpen(false);
    });
})();
