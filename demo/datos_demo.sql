-- Datos de demostración de Mis Finanzas.
-- TODO ES INVENTADO: persona, importes, cuentas y casas. No sale de ningún dato real.
--
-- Uso (con la app arrancada al menos una vez, que es quien crea las tablas):
--     mysql --default-character-set=utf8mb4 -h 127.0.0.1 -P <puerto> -u root misfinanzas < demo/datos_demo.sql
--
-- Se puede repetir: vacía las tablas y las vuelve a llenar igual.
-- Seguro: si encuentra gastos y ninguno es de demo, se para sin borrar nada.

SET NAMES utf8mb4;
SET SESSION cte_max_recursion_depth = 5000;

-- ================= Seguro: nunca borrar datos de verdad =================
DROP PROCEDURE IF EXISTS FuncionComprobarDemo;
DELIMITER //
CREATE PROCEDURE FuncionComprobarDemo()
BEGIN
    IF (SELECT COUNT(*) FROM gastos) > 0 AND (SELECT COUNT(*) FROM gastos WHERE origen = 'demo') = 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Esta base tiene gastos que no son de demo. No se ha tocado nada.';
    END IF;
END//
DELIMITER ;
CALL FuncionComprobarDemo();
DROP PROCEDURE FuncionComprobarDemo;

TRUNCATE TABLE gastos;
TRUNCATE TABLE ingresos;
TRUNCATE TABLE sueldos;
TRUNCATE TABLE patrimonio_lineas;
TRUNCATE TABLE patrimonio_fotos;
TRUNCATE TABLE cartera_cripto;
TRUNCATE TABLE cartera_historia;
TRUNCATE TABLE compra_casa;
TRUNCATE TABLE casas;
TRUNCATE TABLE prestamos;

-- ================= Tablas de apoyo (se borran al final) =================
DROP TEMPORARY TABLE IF EXISTS demo_meses;
CREATE TEMPORARY TABLE demo_meses AS
WITH RECURSIVE m AS (SELECT DATE('2024-01-01') AS mes UNION ALL SELECT mes + INTERVAL 1 MONTH FROM m WHERE mes < '2026-12-01')
SELECT mes FROM m;

DROP TEMPORARY TABLE IF EXISTS demo_dias;
CREATE TEMPORARY TABLE demo_dias AS
WITH RECURSIVE d AS (SELECT DATE('2024-01-01') AS dia UNION ALL SELECT dia + INTERVAL 1 DAY FROM d WHERE dia < '2026-12-24')
SELECT dia FROM d;

-- ================= Préstamos (los pagos son gastos enlazados) =================
INSERT INTO prestamos (id, nombre, a_quien, total, categoria) VALUES
    (1, 'Coche', 'Banco A', 8000.00, 'Coche'),
    (2, 'Cocina', 'Familia', 4000.00, 'Casa y reforma'),
    (3, 'Portátil', 'Tienda', 900.00, 'Ropa y compras');

-- ================= Gastos fijos =================
DROP TEMPORARY TABLE IF EXISTS demo_fijos;
CREATE TEMPORARY TABLE demo_fijos (
    concepto VARCHAR(200), categoria VARCHAR(60), dia INT, importe DECIMAL(12,2),
    varia INT, desde DATE, hasta DATE, cada INT, resto INT, prestamo_id INT NULL);
-- varia = cuánto puede subir o bajar el recibo, en %. cada/resto = cada cuántos meses y en cuál cae.
INSERT INTO demo_fijos VALUES
    ('Alquiler', 'Vivienda', 1, 560.00, 0, '2024-01-01', '2024-05-31', 1, 0, NULL),
    ('Hipoteca', 'Vivienda', 1, 548.30, 0, '2024-06-01', '2025-05-31', 1, 0, NULL),
    ('Hipoteca', 'Vivienda', 1, 521.70, 0, '2025-06-01', '2026-05-31', 1, 0, NULL),
    ('Hipoteca', 'Vivienda', 1, 509.40, 0, '2026-06-01', '2026-12-31', 1, 0, NULL),
    ('Comunidad', 'Vivienda', 5, 58.00, 0, '2024-06-01', '2025-12-31', 1, 0, NULL),
    ('Comunidad', 'Vivienda', 5, 64.00, 0, '2026-01-01', '2026-12-31', 1, 0, NULL),
    ('Luz', 'Vivienda', 12, 46.00, 30, '2024-01-01', '2026-12-31', 1, 0, NULL),
    ('Agua', 'Vivienda', 18, 31.50, 15, '2024-06-01', '2026-12-31', 2, 0, NULL),
    ('Internet y móvil', 'Suscripciones', 8, 39.90, 0, '2024-01-01', '2025-08-31', 1, 0, NULL),
    ('Internet y móvil', 'Suscripciones', 8, 34.90, 0, '2025-09-01', '2026-12-31', 1, 0, NULL),
    ('Series y películas', 'Suscripciones', 15, 12.99, 0, '2024-01-01', '2026-02-28', 1, 0, NULL),
    ('Series y películas', 'Suscripciones', 15, 14.99, 0, '2026-03-01', '2026-12-31', 1, 0, NULL),
    ('Música', 'Suscripciones', 21, 10.99, 0, '2024-01-01', '2026-12-31', 1, 0, NULL),
    ('Gimnasio', 'Salud y deporte', 3, 29.90, 0, '2024-02-01', '2026-12-31', 1, 0, NULL),
    ('Pago Coche (Banco A)', 'Coche', 2, 180.00, 0, '2025-01-01', '2026-12-31', 1, 0, 1),
    ('Pago Cocina (Familia)', 'Casa y reforma', 6, 120.00, 0, '2025-03-01', '2026-12-31', 1, 0, 2),
    ('Pago Portátil (Tienda)', 'Ropa y compras', 9, 150.00, 0, '2024-02-01', '2024-07-31', 1, 0, 3);

INSERT INTO gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, fijo_hasta, prestamo_id, origen)
SELECT m.mes + INTERVAL f.dia - 1 DAY, 1, f.concepto,
       ROUND(f.importe * (1 + f.varia / 100 * (CONV(LEFT(MD5(CONCAT(f.concepto, m.mes)), 6), 16, 10) % 200 - 100) / 100), 2),
       f.categoria, 1, IF(f.concepto = 'Pago Coche (Banco A)', '2028-09-30', NULL), f.prestamo_id, 'demo'
FROM demo_meses m JOIN demo_fijos f ON m.mes BETWEEN f.desde AND f.hasta AND MONTH(m.mes) % f.cada = f.resto
ORDER BY 1;

-- ================= Gastos del día a día =================
DROP TEMPORARY TABLE IF EXISTS demo_variables;
CREATE TEMPORARY TABLE demo_variables (concepto VARCHAR(200), categoria VARCHAR(60), minimo DECIMAL(8,2), maximo DECIMAL(8,2), por_mil INT);
-- por_mil = de cada 1000 días, en cuántos aparece.
INSERT INTO demo_variables VALUES
    ('Supermercado', 'Comida y salir', 16, 58, 170), ('Frutería', 'Comida y salir', 6, 17, 70),
    ('Desayuno fuera', 'Comida y salir', 2.4, 6.5, 190), ('Cena con amigos', 'Comida y salir', 17, 42, 62),
    ('Menú del día', 'Comida y salir', 12, 15.5, 60), ('Gasolina', 'Coche', 38, 57, 40),
    ('Aparcamiento', 'Coche', 2, 9, 30), ('Farmacia', 'Salud y deporte', 5, 23, 26),
    ('Peluquería', 'Salud y deporte', 14, 17, 30), ('Ropa', 'Ropa y compras', 19, 78, 24),
    ('Compra por internet', 'Ropa y compras', 9, 52, 34), ('Cine', 'Ocio y viajes', 7.5, 18, 28),
    ('Concierto', 'Ocio y viajes', 24, 58, 9), ('Bono de transporte', 'Transporte', 10, 21.8, 32),
    ('Ferretería', 'Casa y reforma', 6, 44, 22), ('Regalo de cumpleaños', 'Regalos', 18, 45, 14),
    ('Libros', 'Ocio y viajes', 9, 24, 16);

INSERT INTO gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, origen)
SELECT d.dia, 1, v.concepto,
       ROUND(v.minimo + (v.maximo - v.minimo) * (CONV(SUBSTRING(MD5(CONCAT(v.concepto, d.dia)), 9, 6), 16, 10) % 1000) / 1000, 2),
       v.categoria, 0, 'demo'
FROM demo_dias d JOIN demo_variables v
  ON CONV(LEFT(MD5(CONCAT(d.dia, v.concepto)), 6), 16, 10) % 1000 < v.por_mil
ORDER BY d.dia, v.concepto;

-- ================= Gastos sueltos del año =================
INSERT INTO gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, origen) VALUES
    ('2024-02-01', 0, 'Seguro del coche', 298.00, 'Coche', 0, 'demo'),
    ('2024-04-12', 1, 'Escapada de Semana Santa', 214.50, 'Ocio y viajes', 0, 'demo'),
    ('2024-06-14', 1, 'Mudanza', 260.00, 'Casa y reforma', 0, 'demo'),
    ('2024-07-03', 1, 'Lavadora', 389.00, 'Casa y reforma', 0, 'demo'),
    ('2024-08-09', 1, 'Vacaciones: vuelos', 186.40, 'Ocio y viajes', 0, 'demo'),
    ('2024-08-16', 1, 'Vacaciones: hotel', 412.00, 'Ocio y viajes', 0, 'demo'),
    ('2024-10-10', 1, 'IBI', 241.30, 'Impuestos y gestiones', 0, 'demo'),
    ('2024-12-18', 1, 'Regalos de Navidad', 176.00, 'Regalos', 0, 'demo'),
    ('2025-02-03', 1, 'Seguro del coche', 312.00, 'Coche', 0, 'demo'),
    ('2025-04-18', 1, 'Escapada de Semana Santa', 268.00, 'Ocio y viajes', 0, 'demo'),
    ('2025-05-21', 1, 'ITV', 46.80, 'Coche', 0, 'demo'),
    ('2025-06-12', 1, 'Dentista', 140.00, 'Salud y deporte', 0, 'demo'),
    ('2025-08-04', 1, 'Vacaciones: vuelos', 232.10, 'Ocio y viajes', 0, 'demo'),
    ('2025-08-11', 1, 'Vacaciones: hotel', 486.00, 'Ocio y viajes', 0, 'demo'),
    ('2025-10-09', 1, 'IBI', 247.90, 'Impuestos y gestiones', 0, 'demo'),
    ('2025-11-28', 1, 'Aspirador', 169.00, 'Casa y reforma', 0, 'demo'),
    ('2025-12-19', 1, 'Regalos de Navidad', 198.50, 'Regalos', 0, 'demo'),
    ('2026-02-02', 1, 'Seguro del coche', 305.00, 'Coche', 0, 'demo'),
    ('2026-03-27', 1, 'Neumáticos', 248.00, 'Coche', 0, 'demo'),
    ('2026-04-03', 1, 'Escapada de Semana Santa', 241.70, 'Ocio y viajes', 0, 'demo'),
    ('2026-07-22', 1, 'Aire acondicionado', 540.00, 'Casa y reforma', 0, 'demo'),
    ('2026-08-03', 1, 'Vacaciones: tren', 118.60, 'Ocio y viajes', 0, 'demo'),
    ('2026-08-10', 1, 'Vacaciones: apartamento', 520.00, 'Ocio y viajes', 0, 'demo'),
    ('2026-10-08', 1, 'IBI', 251.20, 'Impuestos y gestiones', 0, 'demo'),
    ('2026-12-04', 1, 'Escapada del puente', 164.00, 'Ocio y viajes', 0, 'demo'),
    ('2026-12-17', 1, 'Regalos de Navidad', 182.40, 'Regalos', 0, 'demo'),
    ('2026-12-23', 1, 'Compra de Nochebuena', 96.35, 'Comida y salir', 0, 'demo'),
    ('2026-12-24', 1, 'Pastelería', 22.80, 'Comida y salir', 0, 'demo');

-- ================= Aportaciones a ahorro e inversión =================
INSERT INTO gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, origen)
SELECT mes + INTERVAL 1 DAY, 1, 'Fondo indexado',
       CASE WHEN mes < '2024-05-01' THEN 150 WHEN mes < '2024-10-01' THEN 60 WHEN mes < '2025-07-01' THEN 150 WHEN mes < '2026-07-01' THEN 200 ELSE 250 END,
       'Ahorro e inversión', 1, 'demo' FROM demo_meses;
INSERT INTO gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, origen)
SELECT mes + INTERVAL 9 DAY, 1, 'Cripto', IF(mes < '2025-06-01', 40, 50), 'Ahorro e inversión', 1, 'demo'
FROM demo_meses WHERE mes NOT IN ('2024-05-01', '2024-06-01', '2024-07-01', '2025-08-01');
INSERT INTO gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, origen) VALUES
    ('2024-03-20', 1, 'Cuenta remunerada', 600.00, 'Ahorro e inversión', 0, 'demo'),
    ('2025-03-28', 1, 'Cuenta remunerada', 800.00, 'Ahorro e inversión', 0, 'demo'),
    ('2025-11-05', 1, 'Cuenta remunerada', 300.00, 'Ahorro e inversión', 0, 'demo'),
    ('2026-03-30', 1, 'Cuenta remunerada', 1100.00, 'Ahorro e inversión', 0, 'demo'),
    ('2026-10-06', 1, 'Cuenta remunerada', 350.00, 'Ahorro e inversión', 0, 'demo');

-- ================= Sueldos e ingresos =================
INSERT INTO sueldos (desde, bruto_anual, neto_mensual, pagas, ticket_mensual, nota) VALUES
    ('2024-01-01', 25200.00, 1662.40, 12, 120.00, 'Sueldo de entrada'),
    ('2024-09-01', 26700.00, 1738.10, 12, 120.00, 'Subida'),
    ('2025-04-01', 28500.00, 1829.75, 12, 120.00, 'Subida'),
    ('2026-01-01', 31800.00, 2004.60, 12, 0.00, 'Cambio de puesto'),
    ('2026-07-01', 33600.00, 2096.30, 12, 0.00, 'Subida');

INSERT INTO ingresos (anio, mes, tipo, concepto, neto, bruto, origen)
SELECT YEAR(m.mes), MONTH(m.mes), 'nomina', 'Nómina', s.neto_mensual, ROUND(s.bruto_anual / s.pagas, 2), 'demo'
FROM demo_meses m JOIN sueldos s ON s.desde = (SELECT MAX(desde) FROM sueldos WHERE desde <= m.mes);
INSERT INTO ingresos (anio, mes, tipo, concepto, neto, bruto, origen)
SELECT YEAR(mes), MONTH(mes), 'ticket', 'Ticket restaurante', 120.00, 120.00, 'demo' FROM demo_meses WHERE mes < '2026-01-01';
INSERT INTO ingresos (anio, mes, tipo, concepto, neto, bruto, origen)
SELECT YEAR(mes), MONTH(mes), 'alquiler', 'Plaza de garaje', IF(mes < '2026-01-01', 70.00, 78.00), NULL, 'demo' FROM demo_meses WHERE mes >= '2024-07-01';
INSERT INTO ingresos (anio, mes, tipo, concepto, neto, bruto, origen) VALUES
    (2024, 3, 'bonus', 'Bonus del año anterior', 910.00, 1250.00, 'demo'),
    (2025, 3, 'bonus', 'Bonus del año anterior', 1380.00, 1900.00, 'demo'),
    (2026, 3, 'bonus', 'Bonus del año anterior', 1790.00, 2500.00, 'demo'),
    (2024, 6, 'otro', 'Devolución de la renta', 312.40, NULL, 'demo'),
    (2025, 6, 'otro', 'Devolución de la renta', 486.10, NULL, 'demo'),
    (2026, 6, 'otro', 'Devolución de la renta', 428.75, NULL, 'demo'),
    (2024, 11, 'factura', 'Web para una tienda', 350.00, 423.50, 'demo'),
    (2025, 5, 'factura', 'Mantenimiento web', 180.00, 217.80, 'demo'),
    (2025, 10, 'factura', 'Web para un estudio', 520.00, 629.20, 'demo'),
    (2026, 2, 'factura', 'Mantenimiento web', 180.00, 217.80, 'demo'),
    (2026, 5, 'factura', 'Catálogo en línea', 640.00, 774.40, 'demo'),
    (2026, 9, 'factura', 'Mantenimiento web', 180.00, 217.80, 'demo'),
    (2026, 11, 'factura', 'Reservas para un local', 460.00, 556.60, 'demo');

-- ================= Cartera cripto =================
-- El precio es solo el de partida: con internet la app lo cambia por el de ahora.
INSERT INTO cartera_cripto (nombre, simbolo, id_api, cantidad, precio_eur, cambio_24h, fecha_precio) VALUES
    ('Bitcoin', 'BTC', 'bitcoin', 0.0885000000, 46200.00, 1.24, NOW()),
    ('Ethereum', 'ETH', 'ethereum', 1.1000000000, 1465.00, -0.82, NOW()),
    ('Solana', 'SOL', 'solana', 11.0000000000, 57.40, 2.31, NOW());

-- Valor de cada día: una tendencia, dos ondas y un poco de ruido. Acaba cerca del valor de la cartera.
SET @decFinal = (SELECT SUM(cantidad * precio_eur) FROM cartera_cripto);
INSERT INTO cartera_historia (fecha, valor)
SELECT dia, ROUND(@decFinal * (0.30 + 0.70 * n / 1088)
    * (1 + 0.17 * SIN(n / 74) * (1 - n / 1088) + 0.12 * SIN(n / 31 + 1) * (1 - POW(n / 1088, 6)) + 0.035 * SIN(n / 6.5) * (1 - POW(n / 1088, 12)))
    * (1 + (CONV(LEFT(MD5(dia), 6), 16, 10) % 1000 - 500) / 22000), 2)
FROM (SELECT dia, DATEDIFF(dia, '2024-01-01') AS n FROM demo_dias) x;

-- ================= Fotos del patrimonio (una al mes) =================
INSERT INTO patrimonio_fotos (fecha, nota, origen)
SELECT LEAST(LAST_DAY(mes), '2026-12-20'),
       CASE mes WHEN '2024-05-01' THEN 'Compra de la casa' WHEN '2026-07-01' THEN 'Subida de sueldo' ELSE NULL END, 'demo'
FROM demo_meses ORDER BY mes;

INSERT INTO patrimonio_lineas (id_foto, cuenta, tipo, importe)
SELECT id, 'Banco A', 'banco', ROUND(1450 + 34 * (id - 1) + CONV(LEFT(MD5(CONCAT('a', id)), 6), 16, 10) % 780, 2) FROM patrimonio_fotos;
INSERT INTO patrimonio_lineas (id_foto, cuenta, tipo, importe)
SELECT id, 'Cuenta remunerada', 'banco', ROUND(IF(id < 5, 46800 + 640 * id, 3900 + 265 * (id - 5) + CONV(LEFT(MD5(CONCAT('b', id)), 6), 16, 10) % 420), 2) FROM patrimonio_fotos;
INSERT INTO patrimonio_lineas (id_foto, cuenta, tipo, importe)
SELECT f.id, 'Fondo indexado', 'inversion',
       ROUND((6200 + (SELECT SUM(g.importe) FROM gastos g WHERE g.concepto = 'Fondo indexado' AND g.fecha <= f.fecha))
             * (1 + 0.0088 * f.id + 0.035 * SIN(f.id / 3.1)), 2) FROM patrimonio_fotos f;
INSERT INTO patrimonio_lineas (id_foto, cuenta, tipo, importe)
SELECT id, 'Acciones', 'inversion', ROUND(2400 * (1 + 0.011 * id + 0.06 * SIN(id / 2.3)), 2) FROM patrimonio_fotos;
INSERT INTO patrimonio_lineas (id_foto, cuenta, tipo, importe)
SELECT f.id, 'Criptos', 'cripto', h.valor FROM patrimonio_fotos f JOIN cartera_historia h ON h.fecha = f.fecha;
INSERT INTO patrimonio_lineas (id_foto, cuenta, tipo, importe)
SELECT id, 'Casa del centro', 'inmueble', 164000 + 1000 * FLOOR((id - 5) / 3) * 1.5 FROM patrimonio_fotos WHERE id >= 5;
INSERT INTO patrimonio_lineas (id_foto, cuenta, tipo, importe)
SELECT id, 'Hipoteca', 'deuda', ROUND(-131200 + 268.4 * (id - 5) + 0.9 * POW(id - 5, 2), 2) FROM patrimonio_fotos WHERE id >= 5;

-- ================= Casas =================
INSERT INTO casas (id, nombre) VALUES (1, 'Casa del centro'), (2, 'Casa del pueblo');
INSERT INTO compra_casa (concepto, importe, orden, casa_id, origen) VALUES
    ('Señal', 3000.00, 1, 1, 'demo'), ('Entrada', 29800.00, 2, 1, 'demo'),
    ('Tasación', 320.00, 3, 1, 'demo'), ('Impuesto de transmisiones', 9840.00, 4, 1, 'demo'),
    ('Notaría', 742.50, 5, 1, 'demo'), ('Registro', 418.20, 6, 1, 'demo'),
    ('Gestoría', 363.00, 7, 1, 'demo'), ('Pintura', 860.00, 8, 1, 'demo'),
    ('Electricista', 640.00, 9, 1, 'demo'), ('Cocina', 4000.00, 10, 1, 'demo'),
    ('Sofá', 749.00, 11, 1, 'demo'), ('Colchón y somier', 612.00, 12, 1, 'demo'),
    ('Mesa y sillas', 385.00, 13, 1, 'demo'), ('Lavadora', 389.00, 14, 1, 'demo'),
    ('Lámparas', 146.80, 15, 1, 'demo'), ('Cortinas', 118.00, 16, 1, 'demo'),
    ('Tejado', 2350.00, 17, 2, 'demo'), ('Ventanas', 1480.00, 18, 2, 'demo'),
    ('Fontanero', 420.00, 19, 2, 'demo'), ('Estufa de leña', 690.00, 20, 2, 'demo'),
    ('Pintura de fachada', 540.00, 21, 2, 'demo');

DROP TEMPORARY TABLE demo_meses;
DROP TEMPORARY TABLE demo_dias;
DROP TEMPORARY TABLE demo_fijos;
DROP TEMPORARY TABLE demo_variables;

SELECT 'Datos de demo cargados' AS resultado, (SELECT COUNT(*) FROM gastos) AS gastos,
       (SELECT COUNT(*) FROM ingresos) AS ingresos, (SELECT COUNT(*) FROM patrimonio_fotos) AS fotos;
