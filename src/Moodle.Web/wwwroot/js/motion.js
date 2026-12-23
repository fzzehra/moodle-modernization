// Sim izi, iz düğmesi ve statik ana sayfadaki sayaçlar (count-up). Stiller: motion.css.
// "Hareketi azalt" tercihinde ve ince işaretçisi olmayan cihazda iz çizilmez; döngü yalnız parçacık varken döner.
(function () {
    var root = document.documentElement, key = 'moodle-trail';
    var LIFE = 600, MAX = 60, COUNT = 600;
    var reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
    var fine = window.matchMedia('(pointer: fine)');
    var enabled = true;
    try { enabled = localStorage.getItem(key) !== 'off'; } catch (e) { }
    // Otomasyonda (navigator.webdriver) süslü efektler varsayılan kapalıdır: tam ekran tuval ve animasyonlar başsız tarayıcıda
    // yazılım çiziminde ana iş parçacığını doldurur ve uzun e2e senaryolarını yavaşlatır. Efekt testleri localStorage
    // 'moodle-fx-automation' = 'on' ile açıkça açar. Gerçek kullanıcılar (webdriver false) etkilenmez.
    var automated = false;
    try { automated = (window.navigator || {}).webdriver === true && localStorage.getItem('moodle-fx-automation') !== 'on'; }
    catch (e) { automated = (window.navigator || {}).webdriver === true; }

    var canvas = null, context = null, particles = [], frame = 0, color = '';

    function allowed() { return enabled && !automated && fine.matches && !reduced.matches; }

    function apply() {
        var button = document.querySelector('[data-trail-toggle]');
        // Yalnız fark varsa yazar; yoksa gözlemci kendi yazdığıyla döngüye girer.
        if (button && button.getAttribute('aria-pressed') !== String(enabled)) button.setAttribute('aria-pressed', String(enabled));
    }

    function clear() {
        particles = [];
        if (context) context.clearRect(0, 0, canvas.width, canvas.height);
    }

    function prepare() {
        if (!canvas) {
            canvas = document.createElement('canvas');
            canvas.className = 'app-trail';
            canvas.setAttribute('aria-hidden', 'true');
            context = canvas.getContext('2d');
        }
        // Gelişmiş gezinme, sunucu HTML'inde olmayan tuvali silebilir.
        if (!canvas.isConnected) document.body.appendChild(canvas);
        var ratio = Math.min(window.devicePixelRatio || 1, 2);
        var width = Math.round(window.innerWidth * ratio), height = Math.round(window.innerHeight * ratio);
        if (canvas.width !== width || canvas.height !== height) { canvas.width = width; canvas.height = height; }
        context.setTransform(ratio, 0, 0, ratio, 0, 0);
    }

    function star(x, y, radius) {
        var waist = radius * 0.28;
        context.beginPath();
        context.moveTo(x, y - radius);
        context.lineTo(x + waist, y - waist);
        context.lineTo(x + radius, y);
        context.lineTo(x + waist, y + waist);
        context.lineTo(x, y + radius);
        context.lineTo(x - waist, y + waist);
        context.lineTo(x - radius, y);
        context.lineTo(x - waist, y - waist);
        context.closePath();
        context.fill();
    }

    function draw(now) {
        frame = 0;
        context.clearRect(0, 0, window.innerWidth, window.innerHeight);
        particles = particles.filter(function (p) { return now - p.born < LIFE; });
        context.fillStyle = color;
        particles.forEach(function (p) {
            var age = Math.max(0, now - p.born) / LIFE;
            context.globalAlpha = 1 - age;
            star(p.x + p.dx * age, p.y + p.dy * age, p.size * (1 - age * 0.5));
        });
        context.globalAlpha = 1;
        if (particles.length) frame = window.requestAnimationFrame(draw);
    }

    document.addEventListener('pointermove', function (event) {
        if (event.pointerType !== 'mouse' || !allowed()) return;
        if (!frame) {
            prepare();
            color = window.getComputedStyle(root).getPropertyValue('--accent').trim();
        }
        particles.push({
            x: event.clientX + (Math.random() - 0.5) * 10, y: event.clientY + (Math.random() - 0.5) * 10,
            dx: (Math.random() - 0.5) * 16, dy: 6 + Math.random() * 14,
            size: 2 + Math.random() * 4, born: window.performance.now()
        });
        if (particles.length > MAX) particles.splice(0, particles.length - MAX);
        if (!frame) frame = window.requestAnimationFrame(draw);
    }, { passive: true });

    document.addEventListener('click', function (event) {
        if (!event.target.closest('[data-trail-toggle]')) return;
        enabled = !enabled;
        try { localStorage.setItem(key, enabled ? 'on' : 'off'); } catch (e) { }
        if (!enabled) clear();
        apply();
    });

    function preferenceChanged() { if (!allowed()) clear(); }
    reduced.addEventListener('change', preferenceChanged);
    fine.addEventListener('change', preferenceChanged);

    var counted = new WeakSet();

    // Metin düğümünün değeri yazılır (düğüm değişmez). Metni başkası değiştirirse (gelişmiş gezinme) sayaç bırakır.
    function countUp(element) {
        if (counted.has(element) || reduced.matches || automated) return;
        var node = element.firstChild;
        if (!node || node.nodeType !== 3 || !/^\s*\d+\s*$/.test(node.nodeValue)) return;
        counted.add(element);
        var original = node.nodeValue, target = Number(original), start = window.performance.now();
        if (target === 0) return;
        var written = node.nodeValue = '0';
        window.requestAnimationFrame(function step(now) {
            if (node.nodeValue !== written) return;
            var done = Math.min(1, Math.max(0, now - start) / COUNT);
            written = node.nodeValue = done < 1 ? String(Math.round(target * done)) : original;
            if (done < 1) window.requestAnimationFrame(step);
        });
    }

    function scan() {
        // Gelişmiş gezinme tuvali siler. Fare hareket ettikçe döngü durmadığı için burada hemen geri eklenir.
        if (canvas && !canvas.isConnected) document.body.appendChild(canvas);
        apply();
        document.querySelectorAll('.app-stat-row dd, [data-countup]').forEach(countUp);
        // Tema değişince süren izin rengi de yenilenir.
        if (frame) color = window.getComputedStyle(root).getPropertyValue('--accent').trim();
    }

    scan();
    new MutationObserver(scan).observe(root, { subtree: true, childList: true, attributes: true, attributeFilter: ['aria-pressed', 'data-theme'] });
})();
