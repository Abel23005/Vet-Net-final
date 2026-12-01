// Confirmación para acciones delicadas. Se usa data-confirm en el <form> en lugar de onclick="..."
// porque la política de seguridad (CSP) del sitio no permite JavaScript escrito dentro del HTML.
document.addEventListener('submit', function (e) {
    var mensaje = e.target && e.target.dataset ? e.target.dataset.confirm : null;
    if (mensaje && !window.confirm(mensaje)) {
        e.preventDefault();
    }
});
