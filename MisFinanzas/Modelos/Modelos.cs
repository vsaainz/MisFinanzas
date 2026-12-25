namespace MisFinanzas.Modelos
{
    // Comentario: Un gasto. bDiaExacto = false cuando en el Excel no venía el día (se guarda el día 1).
    public class Gasto
    {
        public int iId { get; set; }
        public DateTime dtFecha { get; set; } = DateTime.Today;
        public bool bDiaExacto { get; set; } = true;
        public string strConcepto { get; set; } = "";
        public decimal decImporte { get; set; }
        public string strCategoria { get; set; } = "Otros";
        public bool bFijo { get; set; }
        // Comentario: último día en que se paga un gasto fijo (nulo = sin límite). Después ya no se copia.
        public DateTime? dtFijoHasta { get; set; }
        // Comentario: préstamo al que pertenece este pago (nulo = gasto normal).
        public int? iPrestamoId { get; set; }
        public string strOrigen { get; set; } = "app";
    }

    // Comentario: Un ingreso de un mes. strTipo = nomina, bonus, ticket, alquiler, factura u otro.
    public class Ingreso
    {
        public int iId { get; set; }
        public int iAnio { get; set; } = DateTime.Today.Year;
        public int iMes { get; set; } = DateTime.Today.Month;
        public string strTipo { get; set; } = "nomina";
        public string strConcepto { get; set; } = "";
        public decimal decNeto { get; set; }
        public decimal? decBruto { get; set; }
        public string strOrigen { get; set; } = "app";
    }

    // Comentario: El sueldo desde una fecha. El vigente es el último con dtDesde <= hoy.
    public class Sueldo
    {
        public int iId { get; set; }
        public DateTime dtDesde { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        public decimal decBrutoAnual { get; set; }
        public decimal decNetoMensual { get; set; }
        public int iPagas { get; set; } = 12;
        public decimal decTicketMensual { get; set; }
        public string strNota { get; set; } = "";
    }

    // Comentario: Una foto del patrimonio en una fecha con todas sus cuentas.
    public class FotoPatrimonio
    {
        public int iId { get; set; }
        public DateTime dtFecha { get; set; } = DateTime.Today;
        public string strNota { get; set; } = "";
        public List<LineaPatrimonio> lstLineas { get; set; } = new();

        // Comentario: Lo que se tiene menos lo que se debe.
        public decimal decNeto => lstLineas.Sum(l => l.decImporte);
        public decimal decActivos => lstLineas.Where(l => l.decImporte > 0).Sum(l => l.decImporte);
        public decimal decDeuda => -lstLineas.Where(l => l.decImporte < 0).Sum(l => l.decImporte);
        // Comentario: Dinero "líquido": bancos, inversión y cripto (sin la casa ni la hipoteca).
        public decimal decLiquido => lstLineas.Where(l => l.strTipo is "banco" or "inversion" or "cripto").Sum(l => l.decImporte);
        public decimal FuncionTotalTipo(string strTipo) => lstLineas.Where(l => l.strTipo == strTipo).Sum(l => l.decImporte);
    }

    public class LineaPatrimonio
    {
        public int iId { get; set; }
        public string strCuenta { get; set; } = "";
        public string strTipo { get; set; } = "banco";
        public decimal decImporte { get; set; }
    }

    // Comentario: Un préstamo que se va devolviendo, con sus pagos.
    public class Prestamo
    {
        public int iId { get; set; }
        public string strNombre { get; set; } = "";
        public string strAQuien { get; set; } = "";
        public decimal decTotal { get; set; }
        public string strCategoria { get; set; } = "Otros";
        public List<PagoPrestamo> lstPagos { get; set; } = new();
        public decimal decPagado => lstPagos.Sum(p => p.decImporte);
        public decimal decPendiente => Math.Max(0, decTotal - decPagado);
        public int iPorcentaje => decTotal == 0 ? 0 : (int)Math.Min(100, Math.Floor(decPagado / decTotal * 100));
        // Comentario: lo que se está escribiendo en el formulario de pago de este préstamo.
        public DateTime dtPagoNuevo { get; set; } = DateTime.Today;
        public decimal decPagoNuevo { get; set; }
    }

    // Comentario: Un pago de un préstamo (es un gasto enlazado).
    public class PagoPrestamo
    {
        public int iGastoId { get; set; }
        public int iPrestamoId { get; set; }
        public DateTime dtFecha { get; set; }
        public bool bDiaExacto { get; set; } = true;
        public decimal decImporte { get; set; }
    }

    // Comentario: Una casa comprada.
    public class Casa
    {
        public int iId { get; set; }
        public string strNombre { get; set; } = "";
    }

    // Comentario: Un gasto de la compra de una casa.
    public class GastoCasa
    {
        public int iId { get; set; }
        public int iCasaId { get; set; } = 1;
        public string strConcepto { get; set; } = "";
        public decimal decImporte { get; set; }
        public int iOrden { get; set; }
    }

    // Comentario: Un valor para los gráficos (etiqueta, valor y color).
    public record PuntoGrafico(string strEtiqueta, decimal decValor, string strColor = "", string strClave = "");

    // Comentario: Una serie de un gráfico de líneas.
    public record SerieGrafico(string strNombre, string strColor, List<decimal?> lstValores, bool bRellenar = false);

    // Comentario: Textos y colores fijos que usan varias páginas.
    public static class Catalogo
    {
        // Comentario: lo que va a esta categoría no es un gasto: se ve en la página Inversión.
        public const string strCategoriaInversion = "Ahorro e inversión";

        public static readonly string[] arrMeses = { "", "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio",
            "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre" };
        public static readonly string[] arrMesesCortos = { "", "Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic" };

        // Comentario: estos van en hexadecimal porque también los usa el Excel. Se leen bien en claro y en oscuro.
        public static readonly Dictionary<string, string> dicCategorias = new()
        {
            ["Vivienda"] = "#4a7fa0",
            ["Casa y reforma"] = "#6c8fc0",
            ["Ahorro e inversión"] = "#b98212",
            ["Coche"] = "#a8763e",
            ["Comida y salir"] = "#c7566f",
            ["Ropa y compras"] = "#b565a0",
            ["Ocio y viajes"] = "#3c9a8f",
            ["Suscripciones"] = "#7a74c4",
            ["Salud y deporte"] = "#4f9a5c",
            ["Transporte"] = "#8a8a2f",
            ["Regalos"] = "#d0703c",
            ["Impuestos y gestiones"] = "#7d8579",
            ["Otros"] = "#8f9088",
        };

        // Comentario: los colores de aquí abajo son variables de wwwroot/finanzas.css (cambian solos en oscuro).
        public static readonly Dictionary<string, (string strNombre, string strColor)> dicTiposIngreso = new()
        {
            ["nomina"] = ("Nómina", "var(--entra)"),
            ["bonus"] = ("Bonus", "var(--entra-bonus)"),
            ["ticket"] = ("Ticket restaurante", "var(--entra-ticket)"),
            ["alquiler"] = ("Alquiler", "var(--agua)"),
            ["factura"] = ("Facturas", "var(--entra-factura)"),
            ["otro"] = ("Otros", "var(--neutro)"),
        };

        public static readonly Dictionary<string, (string strNombre, string strColor)> dicTiposCuenta = new()
        {
            ["banco"] = ("Bancos", "var(--agua)"),
            ["inversion"] = ("Inversión", "var(--aparta)"),
            ["cripto"] = ("Cripto", "var(--cripto)"),
            ["inmueble"] = ("Casa", "var(--casa)"),
            ["deuda"] = ("Deuda", "var(--debe)"),
        };

        public static string FuncionColorCategoria(string strCategoria) =>
            dicCategorias.TryGetValue(strCategoria, out string? strColor) ? strColor : "#8f9088";

        // Comentario: 1234.5 -> "1.234,50 €" (o "1.235 €" sin decimales).
        public static string FuncionEuros(decimal decValor, bool bDecimales = true) =>
            decValor.ToString(bDecimales ? "#,##0.00" : "#,##0", new System.Globalization.CultureInfo("es-ES")) + " €";
    }
}
