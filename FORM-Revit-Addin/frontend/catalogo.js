// Categorías y familias que muestra el panel.
// Solo las familias con "disponible: true" se pueden configurar; las demás son ejemplos de cada categoría.
// Este repositorio es público: no añadas aquí precios, códigos ni partidas de 011h.
window.FORM_CATALOGO = {
  categorias: [
    { id: "", nombre: "Todas" },
    { id: "EXTERIOR", nombre: "7. Carpintería exterior", incluye: ["WINDOW", "FRENCH_WINDOW"] },
    { id: "WINDOW", nombre: "7.1 Ventanas", sub: true },
    { id: "FRENCH_WINDOW", nombre: "7.2 Balconeras", sub: true },
    { id: "INTERIOR", nombre: "8. Carpintería interior", incluye: ["RESIDENTIAL_DOOR", "INTERIOR_DOOR", "OTHER_DOOR"] },
    { id: "RESIDENTIAL_DOOR", nombre: "8.1 Puerta vivienda", sub: true },
    { id: "INTERIOR_DOOR", nombre: "8.2 Puerta interior", sub: true },
    { id: "OTHER_DOOR", nombre: "8.3 Otras puertas", sub: true },
    { id: "KITCHEN", nombre: "11.1 Cocinas" }
  ],
  // Medidas en milímetros. "hojas" define cómo se dibuja cada hoja.
  familias: [
    { id: "cocina", nombre: "Módulo de cocina", archivo: "CWK_Kitchen_Module_RVT24", categoria: "KITCHEN", longitud: 600, altura: 800, ancho: 600, dibujo: "mueble", disponible: true },
    { id: "ventana-1", nombre: "Ventana de 1 hoja oscilobatiente", categoria: "WINDOW", longitud: 800, altura: 1200, hojas: ["oscilobatiente"] },
    { id: "ventana-2", nombre: "Ventana de 2 hojas", categoria: "WINDOW", longitud: 1400, altura: 1200, hojas: ["batiente", "oscilobatiente"] },
    { id: "balconera-1", nombre: "Balconera con hoja fija", categoria: "FRENCH_WINDOW", longitud: 1600, altura: 2200, hojas: ["oscilobatiente", "fija"] },
    { id: "vivienda-1", nombre: "Puerta de vivienda", categoria: "RESIDENTIAL_DOOR", longitud: 900, altura: 2100, dibujo: "puerta" },
    { id: "interior-1", nombre: "Puerta interior batiente", categoria: "INTERIOR_DOOR", longitud: 800, altura: 2100, dibujo: "puerta" },
    { id: "interior-2", nombre: "Puerta interior corredera", categoria: "INTERIOR_DOOR", longitud: 800, altura: 2100, dibujo: "corredera" },
    { id: "otras-1", nombre: "Puerta con fijo lateral", categoria: "OTHER_DOOR", longitud: 1800, altura: 2400, hojas: ["batiente", "fija"] }
  ]
};
