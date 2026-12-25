# Mis Finanzas

**Tu dinero, en tu propio ordenador.** App web local para Windows que sustituye al Excel de gastos: apuntas lo que gastas y ves cómo crece tu patrimonio con los años.

![Portada de Mis Finanzas, con el patrimonio por capas](docs/img/inicio.png)

> Todo lo que sale en las capturas es inventado: la persona, los importes, las cuentas y la casa.

## Qué hace

- **Gastos** en segundos: importe, concepto e Intro. La categoría se propone sola según lo que hayas apuntado antes.
- **Recibos fijos**, con fecha de fin, que se copian de un mes a otro.
- **Ingresos** mes a mes: nómina, bonus, alquiler, facturas y otros.
- **Patrimonio** por capas: bancos, inversión, cripto y casa, descontando la deuda.
- **Cartera de criptomonedas** con el precio al día (CoinGecko, sin clave).
- **Inversión, nómina, préstamos y compra de casas**, cada una en su página.
- **Copia en Excel** cada mes, o cuando quieras con un botón.
- **Claro y oscuro**, en el PC y en el móvil.

## Capturas

![Gastos de un mes, filtrados por categoría](docs/img/gastos.png)

| Patrimonio | Ingresos |
|---|---|
| ![Patrimonio](docs/img/patrimonio.png) | ![Ingresos](docs/img/ingresos.png) |

| Inversión | Nómina |
|---|---|
| ![Inversión](docs/img/inversion.png) | ![Nómina](docs/img/nomina.png) |

| Portada en oscuro | El año entero en oscuro |
|---|---|
| ![Portada en oscuro](docs/img/inicio_oscuro.png) | ![Gastos del año en oscuro](docs/img/gastos_anio.png) |

<p>
  <img src="docs/img/movil.png" width="280" alt="Portada en el móvil">
  <img src="docs/img/movil_gastos.png" width="280" alt="Gastos en el móvil">
</p>

## El diseño

El patrimonio se dibuja como un terreno que se levanta con los años. Cada color significa siempre lo mismo:

| Color | Significa |
|---|---|
| Azul | Dinero que entra |
| Frambuesa | Dinero que sale |
| Ocre | Lo que inviertes |
| Pino | Lo que es tuyo |
| Malva | Lo que debes |

## Ponerla en marcha

Hace falta Windows, el [SDK de .NET 11](https://dotnet.microsoft.com/download) y MySQL Server 8.4.

1. Copia `MisFinanzas\appsettings.ejemplo.json` como `MisFinanzas\appsettings.json` y pon una clave.
2. Ejecuta `arrancar.ps1`. La primera vez crea su propia base de datos en el puerto 3308; no toca otras MySQL que tengas.
3. Abre http://localhost:5150.

Para pararla, cierra la web y ejecuta `parar.ps1`, que apaga la base de datos.

### Probarla con datos inventados

Con la app arrancada al menos una vez, carga la demo en una base vacía (desde `cmd`):

```
mysql --default-character-set=utf8mb4 -h 127.0.0.1 -P 3308 -u root -p misfinanzas < demo\datos_demo.sql
```

Si la base ya tiene gastos tuyos y ninguno de demo, el script se para sin tocar nada. Si mezclas los tuyos con los de demo, volver a cargarla lo borra todo.

## Privacidad

- Los datos se quedan en tu PC, en tu propia base de datos.
- Lo único que se consulta fuera es el precio de las criptomonedas, y las cantidades que tienes no se envían.
- **No tiene contraseña**: está pensada para usarla en tu ordenador. No la abras a la red.
- La copia del Excel a otra carpeta (`Excel:strCarpetaDrive`) viene apagada.

## Hecha con

C# y Blazor (.NET 11), MySQL con SQL directo, [ClosedXML](https://github.com/ClosedXML/ClosedXML) para el Excel, y gráficos propios en SVG, sin librerías.
