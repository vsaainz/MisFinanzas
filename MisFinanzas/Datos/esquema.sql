-- Comentario: Tablas de Mis Finanzas. La app lo ejecuta al arrancar (si ya existen no hace nada).

-- Comentario: Cada gasto con su fecha. dia_exacto = 0 cuando en el Excel no venía el día (se pone el día 1).
CREATE TABLE IF NOT EXISTS gastos (
    id INT AUTO_INCREMENT PRIMARY KEY,
    fecha DATE NOT NULL,
    dia_exacto TINYINT(1) NOT NULL DEFAULT 1,
    concepto VARCHAR(200) NOT NULL,
    importe DECIMAL(12,2) NOT NULL,
    categoria VARCHAR(60) NOT NULL DEFAULT 'Otros',
    fijo TINYINT(1) NOT NULL DEFAULT 0,
    origen VARCHAR(10) NOT NULL DEFAULT 'app',
    creado DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX ix_gastos_fecha (fecha)
);

-- Comentario: Ingresos por año y mes. tipo = nomina, bonus, ticket, alquiler, factura u otro.
CREATE TABLE IF NOT EXISTS ingresos (
    id INT AUTO_INCREMENT PRIMARY KEY,
    anio INT NOT NULL,
    mes INT NOT NULL,
    tipo VARCHAR(20) NOT NULL,
    concepto VARCHAR(200) NOT NULL,
    neto DECIMAL(12,2) NOT NULL,
    bruto DECIMAL(12,2) NULL,
    origen VARCHAR(10) NOT NULL DEFAULT 'app',
    creado DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX ix_ingresos_anio (anio, mes)
);

-- Comentario: Historial del sueldo: cada vez que cambia se añade una fila con la fecha desde la que vale.
CREATE TABLE IF NOT EXISTS sueldos (
    id INT AUTO_INCREMENT PRIMARY KEY,
    desde DATE NOT NULL,
    bruto_anual DECIMAL(12,2) NOT NULL,
    neto_mensual DECIMAL(12,2) NOT NULL,
    pagas INT NOT NULL DEFAULT 12,
    ticket_mensual DECIMAL(12,2) NOT NULL DEFAULT 0,
    nota VARCHAR(200) NULL
);

-- Comentario: Cada "foto" del patrimonio en una fecha, con sus cuentas en patrimonio_lineas.
CREATE TABLE IF NOT EXISTS patrimonio_fotos (
    id INT AUTO_INCREMENT PRIMARY KEY,
    fecha DATE NOT NULL,
    nota VARCHAR(200) NULL,
    origen VARCHAR(10) NOT NULL DEFAULT 'app'
);

-- Comentario: tipo = banco, inversion, cripto, inmueble o deuda (la deuda va en negativo).
CREATE TABLE IF NOT EXISTS patrimonio_lineas (
    id INT AUTO_INCREMENT PRIMARY KEY,
    id_foto INT NOT NULL,
    cuenta VARCHAR(80) NOT NULL,
    tipo VARCHAR(20) NOT NULL,
    importe DECIMAL(12,2) NOT NULL,
    INDEX ix_lineas_foto (id_foto)
);

-- Comentario: Gastos de la compra de la casa (columnas A y B del Excel).
CREATE TABLE IF NOT EXISTS compra_casa (
    id INT AUTO_INCREMENT PRIMARY KEY,
    concepto VARCHAR(200) NOT NULL,
    importe DECIMAL(12,2) NOT NULL,
    orden INT NOT NULL DEFAULT 0,
    origen VARCHAR(10) NOT NULL DEFAULT 'app',
    creado DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Comentario: Monedas de la cartera fría (lo que haya en plataformas va aparte). id_api = nombre de la moneda en CoinGecko.
-- Se guarda el último precio para poder enseñarlo aunque falle internet.
CREATE TABLE IF NOT EXISTS cartera_cripto (
    id INT AUTO_INCREMENT PRIMARY KEY,
    nombre VARCHAR(80) NOT NULL,
    simbolo VARCHAR(20) NOT NULL,
    id_api VARCHAR(100) NOT NULL UNIQUE,
    cantidad DECIMAL(28,10) NOT NULL,
    precio_eur DECIMAL(24,10) NULL,
    cambio_24h DECIMAL(10,4) NULL,
    fecha_precio DATETIME NULL
);

-- Comentario: Lo que valía la cartera fría cada día. Un día guardado ya no se recalcula aunque cambien las cantidades.
CREATE TABLE IF NOT EXISTS cartera_historia (
    fecha DATE PRIMARY KEY,
    valor DECIMAL(14,2) NOT NULL
);

-- Comentario: Casas compradas. compra_casa.casa_id dice de cuál es cada pago (la columna la añade InicializadorBD).
CREATE TABLE IF NOT EXISTS casas (
    id INT AUTO_INCREMENT PRIMARY KEY,
    nombre VARCHAR(120) NOT NULL
);

-- Comentario: Préstamos que se van devolviendo. Los pagos son gastos con prestamo_id.
CREATE TABLE IF NOT EXISTS prestamos (
    id INT AUTO_INCREMENT PRIMARY KEY,
    nombre VARCHAR(120) NOT NULL,
    a_quien VARCHAR(120) NOT NULL DEFAULT '',
    total DECIMAL(12,2) NOT NULL,
    categoria VARCHAR(60) NOT NULL DEFAULT 'Otros',
    creado DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);
