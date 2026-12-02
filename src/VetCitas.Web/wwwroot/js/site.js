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

    var sinMovimiento = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    // ---------- Barra pública: toma sombra al desplazarse ----------
    var barraPublica = document.getElementById('pub-nav');
    if (barraPublica) {
        var alDesplazar = function () { barraPublica.classList.toggle('scrolled', window.scrollY > 8); };
        window.addEventListener('scroll', alDesplazar, { passive: true });
        alDesplazar();
    }

    // ---------- Confeti de dibujos animados ----------
    // Cada pieza es un <i> con su destino en variables CSS (--dx, --dy, --rot, --c); la animación la hace CSS.
    var coloresConfeti = ['#ffc83d', '#ff5d4d', '#3bb8ff', '#25d1a0', '#7c5cff', '#ff8fc0'];
    function confeti(x, y, cantidad) {
        if (sinMovimiento) return;
        var capa = document.createElement('div');
        capa.className = 'confeti';
        capa.style.left = x + 'px';
        capa.style.top = y + 'px';
        for (var i = 0; i < cantidad; i++) {
            var pieza = document.createElement('i');
            var angulo = Math.random() * Math.PI * 2;
            var distancia = 90 + Math.random() * 200;
            pieza.style.setProperty('--dx', (Math.cos(angulo) * distancia).toFixed(0) + 'px');
            pieza.style.setProperty('--dy', (Math.sin(angulo) * distancia - 60).toFixed(0) + 'px');
            pieza.style.setProperty('--rot', (Math.random() * 720 - 360).toFixed(0) + 'deg');
            pieza.style.setProperty('--c', coloresConfeti[i % coloresConfeti.length]);
            pieza.style.setProperty('--rd', Math.random() > .5 ? '50%' : '2px');
            capa.appendChild(pieza);
        }
        document.body.appendChild(capa);
        setTimeout(function () { capa.remove(); }, 1500);
    }
    // Al mostrarse un aviso de éxito (pago aprobado, cita confirmada...) estalla el confeti desde él.
    var avisoExito = document.querySelector('.flash-ok');
    if (avisoExito) {
        var caja = avisoExito.getBoundingClientRect();
        setTimeout(function () { confeti(caja.left + 44, caja.top + caja.height / 2, 36); }, 380);
    }

    // ---------- Mascotas: las pupilas siguen al cursor y, al tocarlas, "hablan" ----------
    var mascotas = document.querySelectorAll('.mascota');
    if (mascotas.length && !sinMovimiento) {
        var puntero = null, mirando = false;
        var mirar = function () {
            mirando = false;
            if (!puntero) return;
            mascotas.forEach(function (m) {
                var r = m.getBoundingClientRect();
                if (r.bottom < 0 || r.top > window.innerHeight) return;
                var dx = puntero.x - (r.left + r.width / 2), dy = puntero.y - (r.top + r.height * 0.45);
                var dist = Math.hypot(dx, dy) || 1;
                var fuerza = Math.min(dist / 120, 1) * 7;   // unidades del dibujo (el lienzo mide 240)
                var mx = (dx / dist) * fuerza, my = (dy / dist) * fuerza;
                m.querySelectorAll('.pupila').forEach(function (p) {
                    p.style.transform = 'translate(' + mx.toFixed(1) + 'px,' + my.toFixed(1) + 'px)';
                });
            });
        };
        document.addEventListener('pointermove', function (e) {
            puntero = { x: e.clientX, y: e.clientY };
            if (!mirando) { mirando = true; requestAnimationFrame(mirar); }
        }, { passive: true });
    }
    // ---------- Sonidos de las mascotas ----------
    // Son grabaciones reales (carpeta wwwroot/audio). Cada clic reproduce un trozo corto, elegido al azar, de uno de los audios
    // de la mascota. Los audios se descargan solo cuando alguien se acerca a la mascota o la toca, y se decodifican una vez.
    var LADRIDOS = [0.5, 1.2, 1.9, 2.65, 3.3, 4.5, 5.2, 5.9];   // segundo en que empieza cada ladrido de perro-ladrando.mp3
    var trozosPerro = [];
    for (var a = 0; a < LADRIDOS.length; a++) {
        for (var n = 1; n <= 3 && a + n <= LADRIDOS.length; n++) {   // uno, dos o tres ladridos seguidos
            trozosPerro.push([LADRIDOS[a] - 0.12, LADRIDOS[a + n - 1] + 0.4 - (LADRIDOS[a] - 0.12)]);
        }
    }
    // trozos: [inicio, duración] en segundos; todos empiezan y terminan en silencio para que el corte no se note.
    var SONIDOS = {
        perro: [{ url: '/audio/perro-ladrando.mp3', trozos: trozosPerro }],
        gato: [
            { url: '/audio/gato-maullido-1.mp3', trozos: [[0, 0.91]] },
            { url: '/audio/gato-maullido-2.mp3', trozos: [[0.1, 1.0], [2.3, 1.0], [4.2, 1.2], [5.9, 1.1], [7.8, 0.95]] },   // cinco maullidos
            { url: '/audio/gato-nya.mp3', trozos: [[0, 1.42]] }                                                              // un "nya"
        ]
    };
    var contextoSonido = null, sonandoAhora = null;
    function descargar(clip) {
        if (!clip.bytes) {
            clip.bytes = fetch(clip.url).then(function (r) {
                if (!r.ok) throw new Error('audio ' + r.status);
                return r.arrayBuffer();
            }).catch(function (err) { clip.bytes = null; throw err; });
        }
        return clip.bytes;
    }
    ['pointerover', 'pointerdown'].forEach(function (evento) {
        document.addEventListener(evento, function (e) {
            var m = e.target.closest ? e.target.closest('.mascota') : null;
            if (!m) return;
            SONIDOS[m.classList.contains('gato') ? 'gato' : 'perro'].forEach(function (clip) {
                if (!clip.buffer) descargar(clip).catch(function () { });
            });
        }, { passive: true });
    });
    // Descarga anticipada: unos segundos después de cargar la página, para que el primer clic suene sin esperar.
    function descargarAnticipado() {
        setTimeout(function () {
            ['perro', 'gato'].forEach(function (tipo) {
                if (!document.querySelector('.mascota.' + tipo)) return;
                SONIDOS[tipo].forEach(function (clip) { descargar(clip).catch(function () { }); });
            });
        }, 2000);
    }
    if (document.readyState === 'complete') descargarAnticipado();
    else window.addEventListener('load', descargarAnticipado);
    function tocarTrozo(ac, clip) {
        var trozo = clip.trozos[Math.floor(Math.random() * clip.trozos.length)];
        var velocidad = 0.95 + Math.random() * 0.13;   // el tono cambia un poquito en cada clic
        var buffer = clip.buffer, sr = buffer.sampleRate;
        var inicio = Math.max(0, trozo[0]), recorte = Math.min(trozo[1], buffer.duration - inicio);
        // Volumen: el pico del trozo se lleva a ~0,8 (hay grabaciones muy bajas), con un tope para no subir demasiado el ruido de fondo.
        var datos = buffer.getChannelData(0), pico = 0;
        for (var i = Math.floor(inicio * sr), fin = Math.min(datos.length, Math.floor((inicio + recorte) * sr)); i < fin; i++) {
            var v = Math.abs(datos[i]);
            if (v > pico) pico = v;
        }
        var ganancia = Math.min(0.8 / (pico || 1), 8), duracion = recorte / velocidad, t0 = ac.currentTime + 0.01;
        if (sonandoAhora) { try { sonandoAhora.stop(); } catch (err) { } }   // un clic nuevo reemplaza al anterior
        var fuente = ac.createBufferSource(), volumen = ac.createGain(), compresor = ac.createDynamicsCompressor();
        fuente.buffer = buffer;
        fuente.playbackRate.value = velocidad;
        volumen.gain.setValueAtTime(0.0001, t0);
        volumen.gain.linearRampToValueAtTime(ganancia, t0 + 0.012);               // entrada suave
        volumen.gain.setValueAtTime(ganancia, t0 + duracion - 0.1);
        volumen.gain.linearRampToValueAtTime(0.0001, t0 + duracion);              // y fundido corto al final
        fuente.connect(volumen); volumen.connect(compresor); compresor.connect(ac.destination);
        fuente.start(t0, inicio, recorte);
        sonandoAhora = fuente;
    }
    function reproducir(tipo) {
        try {
            if (!contextoSonido) {
                var Contexto = window.AudioContext || window.webkitAudioContext;
                if (!Contexto) return;
                contextoSonido = new Contexto();
            }
            if (contextoSonido.state === 'suspended') contextoSonido.resume();
            var lista = SONIDOS[tipo], clip = lista[Math.floor(Math.random() * lista.length)];
            if (clip.buffer) { tocarTrozo(contextoSonido, clip); return; }
            descargar(clip)
                .then(function (bytes) { return contextoSonido.decodeAudioData(bytes.slice(0)); })
                .then(function (buffer) { clip.buffer = buffer; tocarTrozo(contextoSonido, clip); })
                .catch(function () { /* sin audio: la mascota igual "habla" con la onomatopeya */ });
        } catch (err) { /* sin audio disponible */ }
    }

    document.addEventListener('click', function (e) {
        var m = e.target.closest ? e.target.closest('.mascota') : null;
        if (!m || !m.getAttribute('data-ladrido')) return;
        reproducir(m.classList.contains('gato') ? 'gato' : 'perro');
        var r = m.getBoundingClientRect();
        var onomato = document.createElement('div');
        onomato.className = 'onomato';
        onomato.textContent = m.getAttribute('data-ladrido');
        onomato.style.left = (r.left + r.width / 2) + 'px';
        onomato.style.top = (r.top + 8) + 'px';
        document.body.appendChild(onomato);
        setTimeout(function () { onomato.remove(); }, 1000);
        confeti(r.left + r.width / 2, r.top + r.height / 3, 14);
    });
})();
