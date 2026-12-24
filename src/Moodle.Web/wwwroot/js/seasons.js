// YZ destekli (Claude Code): mevsim efektleri ve "Effects" menüsü (Layout/EffectsMenu.razor).
// <head>'de çalışır: data-season ilk boyamada yazılır; tuval ve menü mantığı belge hazır olunca kurulur.
// Tercihler localStorage'da: moodle-season (auto|winter|spring|summer|autumn), moodle-season-fx (on|off).
(function () {
    'use strict';
    if (window.__moodleSeasons) return;
    window.__moodleSeasons = true;

    var root = document.documentElement;
    // Otomasyonda (navigator.webdriver) süslü efektler varsayılan kapalıdır: tam ekran tuval ve animasyonlar başsız tarayıcıda
    // yazılım çiziminde ana iş parçacığını doldurur ve uzun e2e senaryolarını yavaşlatır. Efekt testleri localStorage
    // 'moodle-fx-automation' = 'on' ile açıkça açar. Gerçek kullanıcılar (webdriver false) etkilenmez.
    var automated = false;
    try { automated = (window.navigator || {}).webdriver === true && localStorage.getItem('moodle-fx-automation') !== 'on'; }
    catch (e) { automated = (window.navigator || {}).webdriver === true; }
    var SEASONS = ['winter', 'spring', 'summer', 'autumn'];
    var KEY_SEASON = 'moodle-season', KEY_FX = 'moodle-season-fx';
    // Tuval yarı çözünürlükte (CSS ile tam ekrana gerilir) ve 15 kare/sn: parçacıklar küçük ve yumuşaktır; yazılım çizimde yük bunun dörtte biridir.
    var IDLE = 30000, FRAME = 66, SCALE = 0.5;
    var reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
    var touch = window.matchMedia('(pointer: coarse), (hover: none)');

    var choice = 'auto', saved = null; // saved: null (kayıt yok) | true | false
    try {
        var s = localStorage.getItem(KEY_SEASON);
        if (s === 'auto' || SEASONS.indexOf(s) >= 0) choice = s;
        var f = localStorage.getItem(KEY_FX);
        if (f === 'on') saved = true; else if (f === 'off') saved = false;
    } catch (e) { }

    // Aralık–Şubat kış, Mart–Mayıs ilkbahar, Haziran–Ağustos yaz, Eylül–Kasım sonbahar.
    function seasonOf(date) {
        var month = date.getMonth();
        if (month === 11 || month <= 1) return 'winter';
        if (month <= 4) return 'spring';
        if (month <= 7) return 'summer';
        return 'autumn';
    }
    function season() { return choice === 'auto' ? seasonOf(new Date()) : choice; }
    function effectOn() { return !automated && (saved === null ? !touch.matches : saved); }

    // Yalnız fark varsa yazar: gelişmiş gezinme html özniteliklerini sunucu HTML'ine döndürürse geri koyar.
    function applyAttribute() {
        var want = effectOn() ? season() : null, now = root.getAttribute('data-season');
        if (want) { if (now !== want) root.setAttribute('data-season', want); }
        else if (now !== null) root.removeAttribute('data-season');
    }
    applyAttribute();
    new MutationObserver(applyAttribute).observe(root, { attributes: true, attributeFilter: ['data-season'] });

    function save() {
        try {
            localStorage.setItem(KEY_SEASON, choice);
            if (saved !== null) localStorage.setItem(KEY_FX, saved ? 'on' : 'off');
        } catch (e) { }
    }

    // ---- Parçacıklar ----
    var canvas = null, context = null, parts = [], frame = 0, last = 0, active = 0, colors = null, kind = '';

    function color(name) { return window.getComputedStyle(root).getPropertyValue('--season-' + name).trim() || '#888'; }
    function readColors() {
        colors = {
            // Parçacıklar metnin arkasından geçebilir: koyu temada daha koyu renk ve düşük alfa (--season-p-*), kontrast için.
            snow: color('p-snow'), leaf: [color('p-leaf-a'), color('p-leaf-b'), color('p-leaf-c')],
            petal: [color('p-petal-a'), color('p-petal-b')], wing: [color('p-wing-a'), color('p-wing-b')],
            alpha: Number.parseFloat(color('p-alpha')) || 0.4
        };
    }

    function running() {
        return !!document.body && effectOn() && !reduced.matches && !document.hidden && window.performance.now() - active < IDLE;
    }

    function ensureCanvas() {
        if (!canvas) {
            canvas = document.createElement('canvas');
            canvas.className = 'app-season';
            canvas.setAttribute('aria-hidden', 'true');
            context = canvas.getContext('2d');
        }
        // Gelişmiş gezinme, sunucu HTML'inde olmayan tuvali silebilir.
        if (!canvas.isConnected) document.body.appendChild(canvas);
        var w = window.innerWidth, h = window.innerHeight;
        var cw = Math.round(w * SCALE), ch = Math.round(h * SCALE);
        if (canvas.width !== cw || canvas.height !== ch) { canvas.width = cw; canvas.height = ch; }
        context.setTransform(SCALE, 0, 0, SCALE, 0, 0);
    }

    function count(name) {
        var base = Math.min(30, Math.max(12, Math.round(window.innerWidth * window.innerHeight / 60000)));
        return name === 'summer' ? Math.max(4, Math.round(base * 0.35)) : name === 'spring' ? Math.round(base * 0.8) : base;
    }

    function spawn(name, anywhere) {
        var w = window.innerWidth, h = window.innerHeight, r = Math.random;
        var p = { x: r() * w, y: anywhere ? r() * h : -20, phase: r() * 6.28, rot: r() * 6.28, size: 3 };
        if (name === 'winter') { p.size = 1.8 + r() * 2.2; p.vy = 18 + r() * 18; p.vx = 0; p.vr = 0; }
        else if (name === 'autumn') { p.size = 5 + r() * 3; p.vy = 22 + r() * 16; p.vx = 6; p.vr = (r() - 0.5) * 1.6; p.c = Math.floor(r() * 3); }
        else if (name === 'spring') { p.size = 3.5 + r() * 2.5; p.vy = 20 + r() * 14; p.vx = 5; p.vr = (r() - 0.5) * 1.2; p.c = Math.floor(r() * 2); }
        else { p.size = 7 + r() * 3; p.y = r() * h; p.vx = 14 + r() * 10; p.vy = 0; p.vr = 0; p.c = Math.floor(r() * 2); }
        return p;
    }

    function reset() {
        kind = season();
        parts = [];
        for (var i = 0, n = count(kind); i < n; i++) parts.push(spawn(kind, true));
    }

    function wings(p, flap) {
        var w = p.size * (0.25 + 0.75 * flap);
        context.fillStyle = colors.wing[p.c];
        [-1, 1].forEach(function (side) {
            context.beginPath();
            context.ellipse(side * w * 0.5, -p.size * 0.25, w * 0.5, p.size * 0.65, 0, 0, 6.2832);
            context.fill();
        });
        context.fillRect(-0.7, -p.size * 0.5, 1.4, p.size);
    }

    function draw(p, t) {
        context.save();
        context.translate(p.x, p.y);
        if (kind === 'winter') {
            context.fillStyle = colors.snow;
            context.beginPath(); context.arc(0, 0, p.size, 0, 6.2832); context.fill();
        } else if (kind === 'summer') {
            context.rotate(Math.PI / 2 + Math.sin(t * 0.6 + p.phase) * 0.5);
            wings(p, Math.abs(Math.sin(t * 6 + p.phase)));
        } else {
            context.rotate(p.rot);
            context.fillStyle = kind === 'autumn' ? colors.leaf[p.c] : colors.petal[p.c];
            context.beginPath();
            if (kind === 'autumn') {
                var s = p.size;
                context.moveTo(-s, 0); context.quadraticCurveTo(0, -s * 0.9, s, 0); context.quadraticCurveTo(0, s * 0.9, -s, 0);
            } else context.ellipse(0, 0, p.size, p.size * 0.55, 0, 0, 6.2832);
            context.fill();
        }
        context.restore();
    }

    function tick(now) {
        frame = 0;
        if (!running()) { if (!effectOn() || reduced.matches) clearCanvas(); return; }
        frame = window.requestAnimationFrame(tick);
        if (now - last < FRAME) return;
        var dt = Math.min(0.1, (now - last) / 1000); last = now;
        ensureCanvas();
        if (!colors) readColors();
        if (kind !== season()) reset();
        if (holesDirty || now - holesAt > HOLE_EVERY) gatherHoles(now);
        var w = window.innerWidth, h = window.innerHeight, t = now / 1000;
        context.clearRect(0, 0, w, h);
        context.globalAlpha = colors.alpha;
        parts.forEach(function (p) {
            if (kind === 'summer') {
                p.x += p.vx * dt; p.y += Math.sin(t * 0.7 + p.phase) * 18 * dt;
                if (p.x > w + 20) { p.x = -20; p.y = Math.random() * h; }
            } else {
                p.y += p.vy * dt; p.x += (p.vx + Math.sin(t * 0.8 + p.phase) * 14) * dt * (kind === 'winter' ? 0.5 : 1); p.rot += p.vr * dt;
                if (p.y > h + 20) { p.y = -20; p.x = Math.random() * w; }
                if (p.x > w + 20) p.x = -20; else if (p.x < -20) p.x = w + 20;
            }
            if (!covered(p.x, p.y)) draw(p, t);
        });
        context.globalAlpha = 1;
    }

    // Metnin bulunduğu dikdörtgenler: parçacık buralarda çizilmez, böylece metin kontrastı parçacıktan etkilenmez.
    // Liste yaklaşık 1,5 sn'de bir ve kaydırma/yeniden boyutlandırmada yenilenir (yalnız döngü çalışırken).
    var holes = [], holesAt = -1e9, holesDirty = true, HOLE_EVERY = 1500, HOLE_MAX = 600;
    function gatherHoles(now) {
        holesAt = now; holesDirty = false; holes = [];
        var nodes = document.querySelectorAll('main h1, main h2, main h3, main p, main li, main a, main label, main dt, main dd, main caption, main th, main td, main span, main b, footer');
        var range = document.createRange(), h = window.innerHeight, w = window.innerWidth;
        for (var i = 0; i < nodes.length && holes.length < HOLE_MAX; i++) {
            var e = nodes[i], own = false;
            for (var c = e.firstChild; c; c = c.nextSibling) if (c.nodeType === 3 && c.nodeValue.trim()) { own = true; break; }
            if (!own) continue;
            range.selectNodeContents(e);
            var r = range.getBoundingClientRect();
            if (r.width < 1 || r.bottom < 0 || r.top > h || r.right < 0 || r.left > w) continue;
            holes.push([r.left - 6, r.top - 4, r.right + 6, r.bottom + 4]);
        }
    }
    function covered(x, y) {
        for (var i = 0; i < holes.length; i++) { var r = holes[i]; if (x > r[0] && x < r[2] && y > r[1] && y < r[3]) return true; }
        return false;
    }
    function dirty() { holesDirty = true; }
    window.addEventListener('scroll', dirty, { capture: true, passive: true });
    window.addEventListener('resize', dirty, { passive: true });

    function clearCanvas() {
        parts = [];
        if (context) { context.setTransform(1, 0, 0, 1, 0, 0); context.clearRect(0, 0, canvas.width, canvas.height); }
    }

    // Etkileşim sayacını yeniler; döngü durmuşsa ve çalışabilirse başlatır. İşleyiciler yalnız bunu yapar.
    function wake() {
        active = window.performance.now();
        if (!frame && running()) {
            if (!parts.length || kind !== season()) reset();
            frame = window.requestAnimationFrame(tick);
        }
    }

    function refresh() {
        applyAttribute();
        syncUi();
        if (!effectOn() || reduced.matches) clearCanvas();
        else wake();
    }

    // ---- Menü ----
    function syncUi() {
        var toggle = document.querySelector('[data-season-toggle]');
        if (toggle && toggle.getAttribute('aria-pressed') !== String(effectOn())) toggle.setAttribute('aria-pressed', String(effectOn()));
        var select = document.querySelector('[data-season-select]');
        if (select && select.value !== choice) select.value = choice;
    }

    function menu() { return document.querySelector('details.app-effects'); }
    function closeMenu(focus) {
        var m = menu();
        if (!m || !m.open) return;
        m.removeAttribute('open');
        if (focus) m.querySelector('summary').focus();
    }

    document.addEventListener('click', function (event) {
        var target = event.target;
        if (target.closest('[data-season-toggle]')) {
            saved = !effectOn();
            save(); refresh();
            return;
        }
        var m = menu();
        if (m && m.open && !m.contains(target)) closeMenu(false);
        // Menüyü açmak hesap menüsünü kapatır; ikisi birlikte açık kalmaz.
        if (target.closest('details.app-effects > summary')) {
            document.querySelectorAll('details.app-account[open]').forEach(function (a) { a.removeAttribute('open'); });
        }
    });
    document.addEventListener('change', function (event) {
        var select = event.target.closest && event.target.closest('[data-season-select]');
        if (!select) return;
        choice = select.value;
        if (saved === false) saved = true; // bir mevsim seçmek efekti açar
        save(); refresh();
    });
    document.addEventListener('keydown', function (event) {
        active = window.performance.now();
        var m = menu();
        if (!m || !m.open) return;
        if (event.key === 'Escape') { closeMenu(true); return; }
        if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && event.target.tagName !== 'SELECT' && m.contains(event.target)) {
            var items = Array.prototype.filter.call(m.querySelectorAll('button, select'), function (el) { return el.offsetParent !== null; });
            var at = items.indexOf(event.target);
            if (at < 0) return;
            event.preventDefault();
            items[(at + (event.key === 'ArrowDown' ? 1 : items.length - 1)) % items.length].focus();
        }
    });
    // Sekmeyle menüden çıkınca kapanır; hesap menüsü fareyle açılınca efekt menüsü kapanır.
    document.addEventListener('focusout', function (event) {
        var m = menu();
        if (m && m.open && m.contains(event.target) && event.relatedTarget && !m.contains(event.relatedTarget)) closeMenu(false);
    });
    document.addEventListener('pointerover', function (event) {
        if (event.target.closest && event.target.closest('details.app-account')) closeMenu(false);
    }, true);

    // ---- Uyandırıcılar: yalnız zaman damgası yazar ----
    document.addEventListener('pointermove', wake, { passive: true });
    document.addEventListener('touchstart', wake, { passive: true });
    window.addEventListener('scroll', wake, { capture: true, passive: true });
    window.addEventListener('resize', wake, { passive: true });
    document.addEventListener('visibilitychange', function () { if (!document.hidden) wake(); });
    reduced.addEventListener('change', refresh);
    touch.addEventListener('change', refresh);

    function start() {
        syncUi();
        wake();
        // Gelişmiş gezinme menüyü yeniden çizebilir: durum yeniden eşitlenir; tema değişince renkler yenilenir.
        new MutationObserver(function (records) {
            records.forEach(function (r) { if (r.attributeName === 'data-theme') colors = null; });
            if (canvas && !canvas.isConnected && frame) ensureCanvas();
            syncUi();
        }).observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['aria-pressed'] });
        new MutationObserver(function () { colors = null; }).observe(root, { attributes: true, attributeFilter: ['data-theme'] });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();
