// Gezinme sonrası başlık odağı: son girdi türünü <html data-input> özniteliğine yazar (app.css fareyle gezinirken
// çerçeveyi gizler) ve etkileşimli sayfa devre bağlanınca başlığı yeniden çizdiğinde kaybolan odağı geri verir.
(function () {
    var root = document.documentElement, mode = null, heading = null;
    // Yalnız fark varsa yazar; gelişmiş gezinme özniteliği silerse gözlemci geri koyar.
    function apply() { if (mode && root.getAttribute('data-input') !== mode) root.setAttribute('data-input', mode); }
    // Kullanıcı bir tuşa ya da fareye dokunduysa odak artık ondadır; geri verilmez.
    function use(next) { mode = next; heading = null; apply(); }

    // FocusOnNavigate'in odakladığı başlık silindiyse ve odak boşta kaldıysa yeni başlığa verilir.
    function restore() {
        if (!heading || heading.isConnected) return;
        if (document.activeElement && document.activeElement !== document.body) { heading = null; return; }
        var next = document.querySelector('main h1');
        if (!next) return;
        heading = next;
        next.setAttribute('tabindex', '-1');
        next.focus({ preventScroll: true });
    }

    document.addEventListener('keydown', function () { use('keyboard'); }, true);
    document.addEventListener('pointerdown', function () { use('pointer'); }, true);
    document.addEventListener('focusin', function (event) {
        heading = event.target.matches('main h1[tabindex="-1"]') ? event.target : null;
    });
    new MutationObserver(function () { apply(); restore(); })
        .observe(root, { subtree: true, childList: true, attributes: true, attributeFilter: ['data-input'] });
})();
