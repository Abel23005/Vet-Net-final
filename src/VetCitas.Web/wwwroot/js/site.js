// Comportamiento común de toda la interfaz. Todo el JavaScript vive en archivos (nunca dentro del HTML)
// porque la política de seguridad (CSP) del sitio no permite scripts en línea.
(function () {
    'use strict';

    var cuerpo = document.body;

    // ---------- Menú lateral en móvil ----------
    document.addEventListener('click', function (e) {
        if (e.target.closest('[data-menu-abrir]')) cuerpo.classList.add('menu-abierto');
        if (e.target.closest('[data-menu-cerrar]')) cuerpo.classList.remove('menu-abierto');
        var toggle = e.target.closest('[data-nav-publico]');
        if (toggle) document.getElementById('pub-nav').classList.toggle('open');
    });
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') cuerpo.classList.remove('menu-abierto');
    });

    // ---------- Avisos que se cierran solos ----------
    function cerrarAviso(aviso) {
        aviso.classList.add('saliendo');
        setTimeout(function () { aviso.remove(); }, 320);
    }
    document.addEventListener('click', function (e) {
        var cerrar = e.target.closest('[data-cerrar]');
        if (cerrar) cerrarAviso(cerrar.closest('.flash'));
    });
    document.querySelectorAll('.flash[data-autocerrar]').forEach(function (a) {
        setTimeout(function () { if (a.isConnected) cerrarAviso(a); }, 7000);
    });

    // ---------- Confirmación para acciones delicadas ----------
    // Un <form data-confirm="mensaje"> abre un diálogo propio en vez del window.confirm del navegador.
    var dialogo = document.getElementById('dlg-confirmar');
    var confirmado = new WeakSet();
    document.addEventListener('submit', function (e) {
        var form = e.target;
        var mensaje = form && form.dataset ? form.dataset.confirm : null;
        if (!mensaje || confirmado.has(form)) return;
        e.preventDefault();

        if (!dialogo || typeof dialogo.showModal !== 'function') {
            if (window.confirm(mensaje)) { confirmado.add(form); form.requestSubmit(); }
            return;
        }
        document.getElementById('dlg-mensaje').textContent = mensaje;
        var ok = document.getElementById('dlg-ok');
        var peligro = /desactiv|cancel|elimin|quitar/i.test(mensaje);
        ok.className = 'btn ' + (peligro ? 'btn-danger-solid' : 'btn-primary');
        dialogo.returnValue = '';
        dialogo.showModal();
        dialogo.addEventListener('close', function alCerrar() {
            dialogo.removeEventListener('close', alCerrar);
            if (dialogo.returnValue === 'ok') { confirmado.add(form); form.requestSubmit(); }
        });
    });

    // ---------- Filtros que se envían solos al cambiar (p. ej. la fecha en el listado de citas) ----------
    document.querySelectorAll('[data-autoenviar]').forEach(function (campo) {
        campo.addEventListener('change', function () { campo.form.requestSubmit(); });
    });

    // ---------- Mostrar / ocultar contraseña ----------
    document.querySelectorAll('[data-reveal-pass]').forEach(function (boton) {
        boton.addEventListener('click', function () {
            var campo = boton.parentElement.querySelector('input');
            var visible = campo.type === 'text';
            campo.type = visible ? 'password' : 'text';
            boton.setAttribute('aria-label', visible ? 'Mostrar contraseña' : 'Ocultar contraseña');
            boton.querySelector('use').setAttribute('href', visible ? '#ic-eye' : '#ic-eye-off');
        });
    });

    // ---------- Entrada animada al hacer scroll (portada) ----------
    var revelables = document.querySelectorAll('.reveal');
    if (revelables.length) {
        if (!('IntersectionObserver' in window)) {
            revelables.forEach(function (el) { el.classList.add('in'); });
        } else {
            var observador = new IntersectionObserver(function (entradas) {
                entradas.forEach(function (entrada) {
                    if (entrada.isIntersecting) {
                        entrada.target.classList.add('in');
                        observador.unobserve(entrada.target);
                    }
                });
            }, { threshold: 0.12, rootMargin: '0px 0px -40px 0px' });
            revelables.forEach(function (el) { observador.observe(el); });
        }
    }

    // ---------- Contadores animados (panel) ----------
    document.querySelectorAll('[data-contar]').forEach(function (el) {
        var meta = parseFloat(el.dataset.contar);
        if (isNaN(meta) || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
        var inicio = performance.now(), duracion = 900;
        function paso(t) {
            var p = Math.min((t - inicio) / duracion, 1);
            el.textContent = Math.round(meta * (1 - Math.pow(1 - p, 3))).toLocaleString('es-PE');
            if (p < 1) requestAnimationFrame(paso);
        }
        el.textContent = '0';
        requestAnimationFrame(paso);
    });
})();
