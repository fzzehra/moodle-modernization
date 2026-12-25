// Bildirim zili (Layout/NotificationBell.razor, docs/NTF-Ortak-Olay-Sozlesmesi.md §6). Sayı sayfa yüklenince, gezinince ve
// SignalR sinyalinde yenilenir; sinyal içerik taşımaz. Açmak okundu yapmaz. SignalR bağlanamazsa zil yine çalışır.
// `void`: işlev hatasını kendi içinde ele alır, beklenmez.
(function () {
    var API = '/api/v1/notifications', HUB = '/hubs/notifications';
    var bell = null, connection = null, token = null, next = null, version = 0;

    function part(selector) { return bell.querySelector(selector); }

    async function get(path) {
        var response = await fetch(path, { credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json' } });
        if (!response.ok) throw new Error('HTTP ' + response.status);
        return response.json();
    }
    async function loadToken() { token = (await get('/api/v1/antiforgery')).token; }

    // keepalive: tıklanan bildirimin sayfasına geçilirken istek yarıda kesilmesin.
    async function post(path) {
        for (var attempt = 0; ; attempt++) {
            if (!token) await loadToken();
            var response = await fetch(API + path, { method: 'POST', credentials: 'same-origin', keepalive: true, headers: { 'X-CSRF-TOKEN': token } });
            if (response.ok) return;
            token = null; // Jeton eskimiş olabilir; bir kez yenisiyle denenir.
            if (response.status !== 400 || attempt) throw new Error('HTTP ' + response.status);
        }
    }

    function showCount(count) {
        var badge = part('.app-bell-count');
        badge.textContent = count > 99 ? '99+' : String(count);
        badge.hidden = count === 0;
        part('summary').setAttribute('aria-label', count ? 'Notifications, ' + count + ' unread' : 'Notifications');
        part('[data-bell-all]').hidden = count === 0;
    }
    async function refreshCount() {
        var current = bell;
        try {
            var result = await get(API + '/unread-count');
            if (bell && bell === current) showCount(result.count);
        } catch { /* Son bilinen sayı kalır; sonraki gezinme ya da sinyalde yeniden denenir. */ }
    }

    function row(item) {
        var li = document.createElement('li'), link = document.createElement('a'), title = document.createElement('span'), time = document.createElement('time');
        // Yalnız uygulama içi yol; "//host" ve "/\host" başka siteye gider.
        link.href = /^\/(?![\/\\])/.test(item.url) ? item.url : '/';
        link.setAttribute('data-bell-id', String(item.id));
        if (!item.read) link.setAttribute('data-unread', '');
        title.textContent = item.title;
        time.setAttribute('datetime', item.createdAt);
        time.textContent = new Date(item.createdAt).toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' });
        link.append(title, time);
        if (!item.read) {
            var unread = document.createElement('span');
            unread.className = 'app-bell-sr';
            unread.textContent = 'Unread';
            link.append(unread);
        }
        li.append(link);
        return li;
    }

    async function loadList(older) {
        var request = ++version, status = part('.app-bell-status'), list = part('ul');
        if (!list.childElementCount) status.textContent = 'Loading…';
        try {
            var page = await get(API + '?limit=20' + (older && next ? '&cursor=' + next : ''));
            if (!bell || request !== version) return; // Daha yeni bir istek ya da çıkış var.
            var rows = page.items.map(function (item) { return row(item); });
            if (older) list.append(...rows); else list.replaceChildren(...rows);
            next = page.nextCursor;
            part('[data-bell-more]').hidden = next === null;
            status.textContent = list.childElementCount ? '' : 'You have no notifications.';
        } catch {
            if (bell && request === version) status.textContent = 'Notifications could not be loaded.';
        }
    }

    function refresh() {
        if (!bell) return;
        void refreshCount();
        if (bell.open) void loadList(false);
    }

    function close(returnFocus) {
        if (!bell || !bell.open) return;
        bell.open = false;
        if (returnFocus) part('summary').focus();
    }

    async function markAll() {
        try { await post('/read-all'); refresh(); }
        catch { if (bell) part('.app-bell-status').textContent = 'Notifications could not be updated.'; }
    }

    function openItem(link) {
        if (!link.hasAttribute('data-unread')) return;
        post('/' + link.getAttribute('data-bell-id') + '/read').then(function () {
            link.removeAttribute('data-unread');
            var unread = link.querySelector('.app-bell-sr');
            if (unread) unread.remove();
            if (bell) void refreshCount();
        }).catch(function () { /* Okunmadı olarak kalır; kullanıcı yeniden tıklayabilir. */ });
    }

    function loadSignalR(source) {
        if (window.signalR) return Promise.resolve();
        return new Promise(function (resolve, reject) {
            var script = document.createElement('script');
            script.src = source; script.onload = resolve; script.onerror = reject;
            document.head.append(script);
        });
    }
    async function connect(current) {
        try {
            await loadSignalR(current.getAttribute('data-signalr'));
            if (bell !== current) return;
            var created = new signalR.HubConnectionBuilder().withUrl(HUB)
                .withAutomaticReconnect({ nextRetryDelayInMilliseconds: function (r) { return Math.min(60000, 2000 * Math.pow(2, r.previousRetryCount)); } })
                .configureLogging(signalR.LogLevel.None).build();
            created.on('changed', refresh);
            created.onreconnected(refresh);
            connection = created;
            await created.start();
            if (connection !== created) created.stop();
            else void refreshCount(); // İlk sayımla bağlantı arasında gelen bildirim kaçmasın.
        } catch { /* Anlık güncelleme yok; sayı gezinince yenilenir. */ }
    }

    // Zil yalnız oturum açıkken sayfadadır; giriş ve çıkış gelişmiş gezinmeyle de olabilir.
    function sync() {
        var found = document.getElementById('app-bell');
        if (found !== bell) {
            if (connection) { connection.stop(); connection = null; }
            token = null; next = null; version++;
            bell = found;
            if (bell) {
                bell.addEventListener('toggle', function (event) {
                    if (event.target !== bell || !bell.open) return;
                    void loadList(false);
                    if (!token) loadToken().catch(function () { });
                });
                void connect(bell);
            }
        }
        if (bell) { close(false); void refreshCount(); }
    }

    document.addEventListener('click', function (event) {
        if (!bell) return;
        if (!bell.contains(event.target)) { close(false); return; }
        var link = event.target.closest('a[data-bell-id]');
        if (link) { openItem(link); if (!(event.ctrlKey || event.metaKey || event.shiftKey)) close(false); }
        else if (event.target.closest('[data-bell-all]')) void markAll();
        else if (event.target.closest('[data-bell-more]')) void loadList(true);
    });
    document.addEventListener('auxclick', function (event) {
        var link = bell && event.button === 1 && event.target.closest('#app-bell a[data-bell-id]');
        if (link) openItem(link);
    });
    document.addEventListener('keydown', function (event) { if (event.key === 'Escape') close(true); });

    sync();
    if (window.Blazor && typeof Blazor.addEventListener === 'function') Blazor.addEventListener('enhancednavigationend', sync);
})();
