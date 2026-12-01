// Formulario de reserva: al elegir veterinario, servicio y fecha se piden al servidor (fetch/AJAX)
// solo los horarios libres, así el usuario no puede escoger una hora ocupada.
(function () {
    var form = document.getElementById('form-cita');
    if (!form) return;

    var vet = document.getElementById('VeterinarioId');
    var servicio = document.getElementById('ServicioId');
    var fecha = document.getElementById('Fecha');
    var hora = document.getElementById('Hora');
    var mensaje = document.getElementById('horarios-mensaje');
    var resumen = document.getElementById('servicio-resumen');
    var seleccionada = hora.dataset.seleccionada || '';

    // No se puede reservar en el pasado (el servidor lo vuelve a validar: esto solo mejora la experiencia).
    fecha.min = new Date().toLocaleDateString('en-CA');

    function mostrarResumenServicio() {
        var opcion = servicio.options[servicio.selectedIndex];
        resumen.textContent = opcion && opcion.dataset.duracion
            ? 'Duración: ' + opcion.dataset.duracion + ' min · Precio: ' + opcion.dataset.precio
            : '';
    }

    async function cargarHorarios() {
        mostrarResumenServicio();
        hora.innerHTML = '';
        if (!vet.value || !servicio.value || !fecha.value) {
            mensaje.textContent = 'Elige veterinario, servicio y fecha para ver los horarios libres.';
            return;
        }

        mensaje.textContent = 'Buscando horarios...';
        var consulta = new URLSearchParams({ veterinarioId: vet.value, servicioId: servicio.value, fecha: fecha.value });
        try {
            var respuesta = await fetch(form.dataset.urlHorarios + '?' + consulta, { headers: { Accept: 'application/json' } });
            if (!respuesta.ok) throw new Error('HTTP ' + respuesta.status);
            var horarios = await respuesta.json();

            if (horarios.length === 0) {
                mensaje.textContent = 'No hay horarios libres ese día. Prueba con otra fecha u otro veterinario.';
                return;
            }
            mensaje.textContent = horarios.length + ' horarios disponibles.';
            horarios.forEach(function (h) {
                var o = document.createElement('option');
                o.value = h;
                o.textContent = h;
                o.selected = h === seleccionada;
                hora.appendChild(o);
            });
        } catch (error) {
            mensaje.textContent = 'No se pudieron cargar los horarios. Intenta de nuevo.';
        }
    }

    [vet, servicio, fecha].forEach(function (c) { c.addEventListener('change', cargarHorarios); });
    cargarHorarios(); // si el formulario vuelve con errores, se restaura la lista y la hora elegida
})();
