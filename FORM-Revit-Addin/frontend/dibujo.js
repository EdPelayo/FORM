// Dibuja el alzado orientativo de una familia como SVG. Los colores salen de styles.css (clases d-...).
window.FORM_DIBUJO = function (familia, longitud, altura, opciones) {
  "use strict";
  const o = opciones || {};
  const W = 400, H = 280, margen = o.cotas ? 46 : 18;
  const escala = Math.min((W - 2 * margen) / longitud, (H - 2 * margen) / altura);
  const w = longitud * escala, h = altura * escala;
  const x = (W - w) / 2, y = (H - h) / 2 + (o.cotas ? 10 : 0);
  const marco = Math.max(4, Math.min(60 * escala, w / 8, h / 8));
  let s = "";

  const rect = function (rx, ry, rw, rh, clase) {
    s += `<rect class="${clase}" x="${rx}" y="${ry}" width="${Math.max(0, rw)}" height="${Math.max(0, rh)}"/>`;
  };
  const linea = function (d, clase) { s += `<path class="${clase}" d="${d}"/>`; };

  const hoja = function (hx, hw, tipo, izquierda) {
    rect(hx + marco / 2, y + marco / 2, hw - marco, h - marco, "d-marco");
    const l = hx + marco, r = hx + hw - marco, a = y + marco, b = y + h - marco, c = (a + b) / 2;
    rect(l, a, r - l, b - a, "d-vidrio");
    if (tipo !== "fija") linea(izquierda ? `M${r} ${a}L${l} ${c}L${r} ${b}` : `M${l} ${a}L${r} ${c}L${l} ${b}`, "d-apertura");
    if (tipo === "oscilobatiente") linea(`M${l} ${b}L${(l + r) / 2} ${a}L${r} ${b}`, "d-apertura");
  };

  rect(x, y, w, h, "d-marco");
  if (familia.hojas) {
    familia.hojas.forEach(function (tipo, i, todas) { hoja(x + w * i / todas.length, w / todas.length, tipo, i % 2 === 1); });
  } else if (familia.dibujo === "mueble") {
    const g = marco / 3;
    const frente = function (fx, fw, tirador) {
      rect(fx + g, y + g, fw - 2 * g, h - 2 * g, "d-panel");
      linea(`M${tirador} ${y + h * 0.12}v${h * 0.22}`, "d-tirador");
    };
    if (o.izquierda) {

      frente(x, w, x + w - marco);
    } else if (o.derecha) {
      frente(x, w, x + marco);
    } else {
      rect(x + g, y + g, w - 2 * g, h - 2 * g, "d-hueco");
      linea(`M${x + g} ${y + h / 2}h${w - 2 * g}`, "d-balda");
    }
  } else {
    rect(x + marco, y + marco, w - 2 * marco, h - marco, "d-panel");
    s += `<circle class="d-pomo" cx="${x + w - marco * 2}" cy="${y + h * 0.52}" r="3.5"/>`;
    if (familia.dibujo === "corredera") linea(`M${x + w * 0.3} ${y + h * 0.3}h${w * 0.4}m-7 -5l7 5l-7 5`, "d-flecha");
  }

  const texto = function (valor) { return valor.toLocaleString("es-ES", { maximumFractionDigits: 1, useGrouping: false }) + " mm"; };
  if (o.cotas) {
    linea(`M${x} ${y - 14}h${w}M${x} ${y - 19}v10M${x + w} ${y - 19}v10M${x - 14} ${y}v${h}M${x - 19} ${y}h10M${x - 19} ${y + h}h10`, "d-cota");
    s += `<text class="d-texto" x="${x + w / 2}" y="${y - 21}">${texto(longitud)}</text>`;
    s += `<text class="d-texto" transform="translate(${x - 21} ${y + h / 2})rotate(-90)">${texto(altura)}</text>`;
  }
  return `<svg viewBox="0 0 ${W} ${H}" role="img" aria-label="Alzado de ${texto(longitud)} por ${texto(altura)}">${s}</svg>`;
};
