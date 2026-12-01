// Gráficos del panel. Los datos llegan desde el servidor en atributos data-* (sin JavaScript dentro del HTML).
(function () {
    if (typeof Chart === 'undefined') return;

    var colores = ['#0f766e', '#f59e0b', '#2563eb', '#dc2626', '#7c3aed', '#64748b'];

    function leer(canvas) {
        return {
            etiquetas: JSON.parse(canvas.dataset.etiquetas),
            valores: JSON.parse(canvas.dataset.valores)
        };
    }

    function crear(id, tipo, opciones) {
        var canvas = document.getElementById(id);
        if (!canvas) return;
        var d = leer(canvas);
        new Chart(canvas, {
            type: tipo,
            data: {
                labels: d.etiquetas,
                datasets: [{
                    label: canvas.dataset.titulo,
                    data: d.valores,
                    backgroundColor: tipo === 'line' ? 'rgba(15,118,110,.15)' : colores,
                    borderColor: '#0f766e',
                    fill: tipo === 'line',
                    tension: .3
                }]
            },
            options: Object.assign({ responsive: true, maintainAspectRatio: false }, opciones)
        });
    }

    crear('grafico-estados', 'doughnut', { plugins: { legend: { position: 'bottom' } } });
    crear('grafico-ingresos', 'line', { plugins: { legend: { display: false } }, scales: { y: { beginAtZero: true } } });
    crear('grafico-servicios', 'bar', { indexAxis: 'y', plugins: { legend: { display: false } }, scales: { x: { beginAtZero: true, ticks: { precision: 0 } } } });
})();
