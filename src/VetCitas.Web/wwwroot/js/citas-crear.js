// Formulario de reserva. Al elegir veterinario, servicio y fecha se piden al servidor (fetch/AJAX) solo los
// horarios libres, así la persona no puede escoger una hora ocupada. Los horarios se dibujan como botones y
// el resumen de la derecha se actualiza en vivo. El servidor vuelve a validar todo: esto solo mejora la experiencia.
(function () {
    'use strict';
    var form = document.getElementById('form-cita');
    if (!form) return;

    var mascota = document.getElementById('MascotaId');
    var fecha = document.getElementById('Fecha');
    var hora = document.getElementById('Hora'); // campo oculto: es el que se envía
    var contenedor = document.getElementById('slots');
    var mensaje = document.getElementById('horarios-mensaje');
    var seleccionada = hora.value || ''; // si el formulario vuelve con errores, se restaura la hora elegida

    // No se puede reservar en el pasado.
    fecha.min = new Date().toLocaleDateString('en-CA');

    function marcado(nombre) { return form.querySelector('input[name="' + nombre + '"]:checked'); }
    function texto(id, valor) { document.getElementById(id).textContent = valor || '—'; }

    function decir(textoMensaje, esError) {
        mensaje.className = 'slots-msg mt-2' + (esError ? ' error' : '');
        mensaje.querySelector('span').textContent = textoMensaje;
    }

    function actualizarResumen() {
        var s = marcado('ServicioId');
        var v = marcado('VeterinarioId');
        var m = mascota.options[mascota.selectedIndex];
        texto('sum-mascota', m && m.value ? m.text : '');
        texto('sum-servicio', s ? s.dataset.nombre : '');
        texto('sum-duracion', s ? s.dataset.duracion + ' min' : '');
        texto('sum-vet', v ? v.dataset.nombre : '');
        texto('sum-total', s ? s.dataset.precio : '');

        var partes = '';
        if (fecha.value) {
            partes = new Date(fecha.value + 'T00:00').toLocaleDateString('es-PE', { weekday: 'short', day: 'numeric', month: 'short' });
            if (hora.value) partes += ' · ' + hora.value;
        }
        texto('sum-fecha', partes);
    }

    function elegirHora(valor) {
        hora.value = valor;
        contenedor.querySelectorAll('.slot').forEach(function (b) {
            var activo = b.dataset.hora === valor;
            b.classList.toggle('on', activo);
            b.setAttribute('aria-checked', activo ? 'true' : 'false');
        });
        actualizarResumen();
    }

    async function cargarHorarios() {
        actualizarResumen();
        contenedor.innerHTML = '';
        hora.value = '';

        var s = marcado('ServicioId');
        var v = marcado('VeterinarioId');
        if (!v || !s || !fecha.value) {
            decir('Elige veterinario, servicio y fecha para ver los horarios libres.');
            return;
        }

        decir('Buscando horarios libres...');
        var consulta = new URLSearchParams({ veterinarioId: v.value, servicioId: s.value, fecha: fecha.value });
        try {
            var respuesta = await fetch(form.dataset.urlHorarios + '?' + consulta, { headers: { Accept: 'application/json' } });
            if (!respuesta.ok) throw new Error('HTTP ' + respuesta.status);
            var horarios = await respuesta.json();

            if (horarios.length === 0) {
                decir('No hay horarios libres ese día. Prueba con otra fecha u otro veterinario.');
                return;
            }
            decir(horarios.length + (horarios.length === 1 ? ' horario disponible' : ' horarios disponibles') + '. Elige uno.');
            horarios.forEach(function (h) {
                var b = document.createElement('button');
                b.type = 'button';
                b.className = 'slot';
                b.textContent = h;
                b.dataset.hora = h;
                b.setAttribute('role', 'radio');
                b.setAttribute('aria-checked', 'false');
                b.addEventListener('click', function () { elegirHora(h); });
                contenedor.appendChild(b);
            });
            if (seleccionada && horarios.indexOf(seleccionada) >= 0) elegirHora(seleccionada);
            seleccionada = '';
        } catch (error) {
            decir('No se pudieron cargar los horarios. Intenta de nuevo.', true);
        }
    }

    form.addEventListener('change', function (e) {
        var n = e.target.name;
        if (n === 'MascotaId') actualizarResumen();
        if (n === 'ServicioId' || n === 'VeterinarioId' || n === 'Fecha') cargarHorarios();
    });

    // Antes de enviar se avisa si falta el horario (el campo oculto no lo valida el navegador).
    form.addEventListener('submit', function (e) {
        if (!hora.value && marcado('ServicioId') && marcado('VeterinarioId') && fecha.value) {
            e.preventDefault();
            decir('Elige uno de los horarios disponibles para continuar.', true);
            contenedor.scrollIntoView({ behavior: 'smooth', block: 'center' });
        }
    });

    cargarHorarios();
})();
