// Gráficos del panel. Los datos llegan desde el servidor en atributos data-* (sin JavaScript dentro del HTML).
// Aquí solo se configura cómo se ven: estilo de dibujo animado (contornos de tinta gruesos, colores planos, rebote).
(function () {
    if (typeof Chart === 'undefined') return;

    var tinta = '#1f1235';
    var gris = '#5a4a7a';
    var linea = 'rgba(31, 18, 53, .14)';
    var moneda = new Intl.NumberFormat('es-PE', { style: 'currency', currency: 'PEN', maximumFractionDigits: 0 });
    var sinMovimiento = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    // Color por estado de cita: el mismo código de colores que las etiquetas de la interfaz.
    var coloresEstado = { Pendiente: '#ffc83d', Confirmada: '#3bb8ff', Atendida: '#25d1a0', Cancelada: '#ddd3f3' };
    var paleta = ['#25d1a0', '#ffc83d', '#3bb8ff', '#7c5cff', '#ff5d4d', '#ff8fc0'];

    Chart.defaults.font.family = "'Fredoka', system-ui, sans-serif";
    Chart.defaults.font.size = 13;
    Chart.defaults.font.weight = '600';
    Chart.defaults.color = tinta;
    Chart.defaults.animation = sinMovimiento ? false : { duration: 1300, easing: 'easeOutBack' };
    Chart.defaults.plugins.tooltip.backgroundColor = '#ffc83d';
    Chart.defaults.plugins.tooltip.titleColor = tinta;
    Chart.defaults.plugins.tooltip.bodyColor = tinta;
    Chart.defaults.plugins.tooltip.borderColor = tinta;
    Chart.defaults.plugins.tooltip.borderWidth = 3;
    Chart.defaults.plugins.tooltip.padding = 12;
    Chart.defaults.plugins.tooltip.cornerRadius = 12;
    Chart.defaults.plugins.tooltip.titleFont = { weight: '700', size: 14 };
    Chart.defaults.plugins.tooltip.boxPadding = 5;
    Chart.defaults.plugins.tooltip.caretSize = 8;

    function leer(canvas) {
        return {
            etiquetas: JSON.parse(canvas.dataset.etiquetas),
            valores: JSON.parse(canvas.dataset.valores)
        };
    }

    // Texto en el centro de la dona: el total de citas.
    var textoCentral = {
        id: 'textoCentral',
        afterDraw: function (chart) {
            if (chart.config.type !== 'doughnut') return;
            var total = chart.data.datasets[0].data.reduce(function (a, b) { return a + b; }, 0);
            var area = chart.chartArea;
            var x = (area.left + area.right) / 2, y = (area.top + area.bottom) / 2;
            var ctx = chart.ctx;
            ctx.save();
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.fillStyle = tinta;
            ctx.font = "400 44px 'Lilita One', 'Fredoka', sans-serif";
            ctx.fillText(total, x, y - 6);
            ctx.fillStyle = gris;
            ctx.font = "700 12px 'Fredoka', sans-serif";
            ctx.fillText('CITAS', x, y + 24);
            ctx.restore();
        }
    };

    function estados(canvas) {
        var d = leer(canvas);
        new Chart(canvas, {
            type: 'doughnut',
            data: {
                labels: d.etiquetas,
                datasets: [{
                    data: d.valores,
                    backgroundColor: d.etiquetas.map(function (e, i) { return coloresEstado[e] || paleta[i % paleta.length]; }),
                    borderColor: tinta, borderWidth: 3, spacing: 2, borderRadius: 6, hoverOffset: 10
                }]
            },
            options: {
                responsive: true, maintainAspectRatio: false, cutout: '64%',
                animation: sinMovimiento ? false : { animateRotate: true, animateScale: true, duration: 1400, easing: 'easeOutBack' },
                plugins: { legend: { position: 'bottom', labels: { usePointStyle: true, pointStyle: 'rectRounded', boxWidth: 14, boxHeight: 14, padding: 16, color: tinta } } }
            },
            plugins: [textoCentral]
        });
    }

    function ingresos(canvas) {
        var d = leer(canvas);
        var ctx = canvas.getContext('2d');
        var degradado = ctx.createLinearGradient(0, 0, 0, canvas.parentElement.clientHeight || 270);
        degradado.addColorStop(0, 'rgba(255, 200, 61, .85)');
        degradado.addColorStop(1, 'rgba(255, 200, 61, .12)');
        new Chart(canvas, {
            type: 'line',
            data: {
                labels: d.etiquetas,
                datasets: [{
                    label: canvas.dataset.titulo, data: d.valores,
                    borderColor: tinta, borderWidth: 4, backgroundColor: degradado, fill: true, tension: .32,
                    pointRadius: 7, pointHoverRadius: 10, pointBackgroundColor: '#ff5d4d', pointBorderColor: tinta, pointBorderWidth: 3
                }]
            },
            options: {
                responsive: true, maintainAspectRatio: false,
                interaction: { intersect: false, mode: 'index' },
                plugins: { legend: { display: false }, tooltip: { callbacks: { label: function (c) { return ' ' + moneda.format(c.parsed.y); } } } },
                scales: {
                    x: { grid: { display: false }, border: { color: tinta, width: 3 } },
                    y: { beginAtZero: true, border: { color: tinta, width: 3 }, grid: { color: linea }, ticks: { callback: function (v) { return moneda.format(v); } } }
                }
            }
        });
    }

    function servicios(canvas) {
        var d = leer(canvas);
        new Chart(canvas, {
            type: 'bar',
            data: {
                labels: d.etiquetas,
                datasets: [{
                    label: canvas.dataset.titulo, data: d.valores,
                    backgroundColor: d.etiquetas.map(function (e, i) { return paleta[i % paleta.length]; }),
                    borderColor: tinta, borderWidth: 3, borderRadius: 10, borderSkipped: false, barThickness: 26
                }]
            },
            options: {
                indexAxis: 'y', responsive: true, maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: {
                    x: { beginAtZero: true, border: { color: tinta, width: 3 }, grid: { color: linea }, ticks: { precision: 0 } },
                    y: { grid: { display: false }, border: { color: tinta, width: 3 }, ticks: { color: tinta, font: { weight: '700' } } }
                }
            }
        });
    }

    var c;
    if ((c = document.getElementById('grafico-estados'))) estados(c);
    if ((c = document.getElementById('grafico-ingresos'))) ingresos(c);
    if ((c = document.getElementById('grafico-servicios'))) servicios(c);
})();
