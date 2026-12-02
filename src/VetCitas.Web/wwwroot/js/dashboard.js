// Gráficos del panel. Los datos llegan desde el servidor en atributos data-* (sin JavaScript dentro del HTML).
// Aquí solo se configura cómo se ven: la paleta y tipografía de la marca.
(function () {
    if (typeof Chart === 'undefined') return;

    var TEAL = '#0f766e';
    var tinta = '#0e2f3a';
    var gris = '#5c7480';
    var linea = 'rgba(14, 47, 58, .07)';
    var moneda = new Intl.NumberFormat('es-PE', { style: 'currency', currency: 'PEN', maximumFractionDigits: 0 });

    // Color por estado de cita: el mismo código de colores que las etiquetas de la interfaz.
    var coloresEstado = { Pendiente: '#f2a93b', Confirmada: '#2f6fde', Atendida: '#1f9d6a', Cancelada: '#a9b9bf' };
    var paleta = ['#0f766e', '#f2a93b', '#2f6fde', '#8d6fe0', '#e0566b'];

    Chart.defaults.font.family = "'DM Sans', system-ui, sans-serif";
    Chart.defaults.font.size = 12.5;
    Chart.defaults.color = gris;
    Chart.defaults.plugins.tooltip.backgroundColor = tinta;
    Chart.defaults.plugins.tooltip.padding = 12;
    Chart.defaults.plugins.tooltip.cornerRadius = 12;
    Chart.defaults.plugins.tooltip.titleFont = { weight: '700', size: 13 };
    Chart.defaults.plugins.tooltip.boxPadding = 5;
    Chart.defaults.plugins.tooltip.caretSize = 6;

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
            ctx.font = "600 34px 'Fraunces', Georgia, serif";
            ctx.fillText(total, x, y - 6);
            ctx.fillStyle = gris;
            ctx.font = "600 12px 'DM Sans', sans-serif";
            ctx.fillText('CITAS', x, y + 20);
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
                    borderWidth: 0, spacing: 3, borderRadius: 8, hoverOffset: 6
                }]
            },
            options: {
                responsive: true, maintainAspectRatio: false, cutout: '72%',
                plugins: { legend: { position: 'bottom', labels: { usePointStyle: true, pointStyle: 'circle', boxWidth: 8, boxHeight: 8, padding: 16 } } }
            },
            plugins: [textoCentral]
        });
    }

    function ingresos(canvas) {
        var d = leer(canvas);
        var ctx = canvas.getContext('2d');
        var degradado = ctx.createLinearGradient(0, 0, 0, canvas.parentElement.clientHeight || 270);
        degradado.addColorStop(0, 'rgba(15, 118, 110, .32)');
        degradado.addColorStop(1, 'rgba(15, 118, 110, 0)');
        new Chart(canvas, {
            type: 'line',
            data: {
                labels: d.etiquetas,
                datasets: [{
                    label: canvas.dataset.titulo, data: d.valores,
                    borderColor: TEAL, borderWidth: 3, backgroundColor: degradado, fill: true, tension: .38,
                    pointRadius: 5, pointHoverRadius: 7, pointBackgroundColor: '#fff', pointBorderColor: TEAL, pointBorderWidth: 3
                }]
            },
            options: {
                responsive: true, maintainAspectRatio: false,
                interaction: { intersect: false, mode: 'index' },
                plugins: { legend: { display: false }, tooltip: { callbacks: { label: function (c) { return ' ' + moneda.format(c.parsed.y); } } } },
                scales: {
                    x: { grid: { display: false }, border: { display: false } },
                    y: { beginAtZero: true, border: { display: false }, grid: { color: linea }, ticks: { callback: function (v) { return moneda.format(v); } } }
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
                    backgroundColor: d.etiquetas.map(function (e, i) { return i === 0 ? TEAL : 'rgba(15, 118, 110, ' + Math.max(.28, .75 - i * .13) + ')'; }),
                    borderRadius: 10, borderSkipped: false, barThickness: 22
                }]
            },
            options: {
                indexAxis: 'y', responsive: true, maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: {
                    x: { beginAtZero: true, border: { display: false }, grid: { color: linea }, ticks: { precision: 0 } },
                    y: { grid: { display: false }, border: { display: false }, ticks: { color: tinta, font: { weight: '600' } } }
                }
            }
        });
    }

    var c;
    if ((c = document.getElementById('grafico-estados'))) estados(c);
    if ((c = document.getElementById('grafico-ingresos'))) ingresos(c);
    if ((c = document.getElementById('grafico-servicios'))) servicios(c);
})();
