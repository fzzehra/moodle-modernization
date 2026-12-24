// Sayfalar arası yumuşak geçiş: Blazor gelişmiş gezinmesi (aynı belgede DOM yaması) document.startViewTransition ile sarılır.
// Eski görüntü yama öncesi alınır; yeni görüntü `enhancednavigationend` sonrası. Ders kartı → ders sayfası geçişinde kart
// "course-hero" adıyla büyüyerek sayfanın içerik alanına dönüşür. Stiller: transitions.css.
// Desteklemeyen tarayıcıda, "hareketi azalt" tercihinde, aynı yola gezinmede ve form gönderiminde hiçbir şey yapılmaz.
(function () {
    var root = document.documentElement;
    if (typeof document.startViewTransition !== 'function') return;
    // Otomasyonda (navigator.webdriver) süslü efektler varsayılan kapalıdır: tam ekran tuval ve animasyonlar başsız tarayıcıda
    // yazılım çiziminde ana iş parçacığını doldurur ve uzun e2e senaryolarını yavaşlatır. Efekt testleri localStorage
    // 'moodle-fx-automation' = 'on' ile açıkça açar. Gerçek kullanıcılar (webdriver false) etkilenmez.
    var automated = false;
    try { automated = (window.navigator || {}).webdriver === true && localStorage.getItem('moodle-fx-automation') !== 'on'; }
    catch (e) { automated = (window.navigator || {}).webdriver === true; }
    if (automated) return;
    var reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
    var TIMEOUT = 1500;
    var lastPath = location.pathname, clicked = null, active = false;

    // Gezinme olayı hedef adresi taşımaz; son tıklanan bağlantıdan okunur (geri/ileri düğmesinde adres zaten yenidir).
    document.addEventListener('click', function (event) {
        var link = event.target.closest && event.target.closest('a[href]');
        var plain = link && !event.defaultPrevented && event.button === 0 && !(event.metaKey || event.ctrlKey || event.shiftKey || event.altKey)
            && (!link.target || link.target === '_self') && !link.hasAttribute('download');
        clicked = plain ? { link: link, href: link.href, at: Date.now() } : null;
    }, true);

    function courseId(path) { var match = /^\/courses\/(\d+)\/?$/.exec(path); return match ? match[1] : null; }

    function start() {
        if (active || reduced.matches) return;
        var from = clicked && Date.now() - clicked.at < 2000 ? clicked : null;
        clicked = null;
        var target = new URL(from ? from.href : location.href, location.href);
        if (target.origin !== location.origin || target.pathname === lastPath) return;

        var source = from && courseId(target.pathname) ? from.link.closest('li, tr, article') : null;
        var finish = null, ended = new Promise(function (resolve) { finish = resolve; });
        var timer = setTimeout(finish, TIMEOUT);
        var watch = new MutationObserver(function () { if (active && !root.classList.contains('vt-active')) root.classList.add('vt-active'); });
        active = true;
        root.classList.add('vt-active');
        watch.observe(root, { attributes: true, attributeFilter: ['class'] });
        if (source) source.style.viewTransitionName = 'course-hero';

        function cleanup() {
            clearTimeout(timer);
            watch.disconnect();
            active = false;
            root.classList.remove('vt-active');
            if (source) source.style.viewTransitionName = '';
            var hero = document.querySelector('[data-vt-hero]');
            if (hero) { hero.style.viewTransitionName = ''; hero.removeAttribute('data-vt-hero'); }
            lastPath = location.pathname;
        }
        start.finish = finish;
        var transition;
        try {
            transition = document.startViewTransition(function () {
                return ended.then(function () {
                    if (source) source.style.viewTransitionName = '';
                    // Ders sayfasının içeriği API'den sonra çizildiği için hedef, hemen gelen <main>'dir (kart sayfa alanına büyür).
                    var main = source ? document.querySelector('main.app-main') : null;
                    if (main) { main.setAttribute('data-vt-hero', ''); main.style.viewTransitionName = 'course-hero'; }
                });
            });
        } catch (error) { cleanup(); return; }
        transition.finished.then(cleanup, cleanup);
    }

    function wire() {
        Blazor.addEventListener('enhancednavigationstart', start);
        Blazor.addEventListener('enhancednavigationend', function () {
            if (start.finish) start.finish();
            if (!active) lastPath = location.pathname;
        });
    }
    if (window.Blazor && typeof Blazor.addEventListener === 'function') wire();
    else document.addEventListener('DOMContentLoaded', function () { if (window.Blazor && typeof Blazor.addEventListener === 'function') wire(); });
})();
