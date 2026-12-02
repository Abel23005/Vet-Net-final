// Pantalla de pago: da formato al escribir (grupos de 4 dígitos, vencimiento MM/AA) y refleja los datos
// en la tarjeta de vista previa. Es solo presentación: el servidor valida y procesa el pago.
(function () {
    'use strict';
    var numero = document.getElementById('Tarjeta_Numero');
    if (!numero) return;

    var titular = document.getElementById('Tarjeta_Titular');
    var vence = document.getElementById('Tarjeta_Vencimiento');
    var cvv = document.getElementById('Tarjeta_Cvv');

    var vNumero = document.getElementById('cc-num');
    var vTitular = document.getElementById('cc-titular');
    var vVence = document.getElementById('cc-vence');
    var vMarca = document.getElementById('cc-marca');

    function digitos(texto) { return texto.replace(/\D/g, ''); }

    function marca(d) {
        if (/^4/.test(d)) return 'VISA';
        if (/^(5[1-5]|2[2-7])/.test(d)) return 'MASTERCARD';
        if (/^3[47]/.test(d)) return 'AMEX';
        return 'TARJETA';
    }

    function pintar() {
        var d = digitos(numero.value).slice(0, 19);
        numero.value = d.replace(/(.{4})/g, '$1 ').trim();

        // Vista previa: se rellena con puntos hasta completar 16 dígitos.
        var relleno = (d + '••••••••••••••••').slice(0, Math.max(16, d.length));
        vNumero.textContent = relleno.replace(/(.{4})/g, '$1 ').trim();
        vMarca.textContent = marca(d);
        vTitular.textContent = titular.value.trim() || 'Nombre del titular';
        vVence.textContent = vence.value || 'MM/AA';
    }

    function formatearVencimiento() {
        var d = digitos(vence.value).slice(0, 4);
        vence.value = d.length >= 3 ? d.slice(0, 2) + '/' + d.slice(2) : d;
    }

    numero.addEventListener('input', pintar);
    titular.addEventListener('input', pintar);
    vence.addEventListener('input', function () { formatearVencimiento(); pintar(); });
    cvv.addEventListener('input', function () { cvv.value = digitos(cvv.value).slice(0, 4); });

    // Botones de la demostración: rellenan una tarjeta de prueba de la pasarela simulada.
    document.querySelectorAll('[data-demo-tarjeta]').forEach(function (boton) {
        boton.addEventListener('click', function () {
            var anio = (new Date().getFullYear() + 3) % 100;
            numero.value = boton.dataset.numero;
            titular.value = boton.dataset.titular || 'Cliente Demo';
            vence.value = '12/' + (anio < 10 ? '0' + anio : anio);
            cvv.value = '123';
            pintar();
            [numero, titular, vence, cvv].forEach(function (c) { c.classList.remove('input-validation-error'); });
        });
    });

    pintar();
})();
