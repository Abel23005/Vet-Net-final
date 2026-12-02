// Se ejecuta en el <head>, antes de pintar: activa las animaciones de entrada solo si hay JavaScript.
// (Sin JavaScript, todo el contenido se ve normal; nada queda oculto esperando una animación.)
document.documentElement.classList.add('js');
