using ClosedXML.Excel;
using MisFinanzas.Modelos;

namespace MisFinanzas.Servicios
{
    // Comentario: Genera el duplicado en Excel con todos los datos de la app, con formato para que se lea bien.
    // Se guarda como MisFinanzas_AAAA-MM.xlsx (uno por mes) y como MisFinanzas.xlsx (siempre el último).
    public class ServicioExcel
    {
        private readonly string m_strCarpeta;
        private readonly string m_strCarpetaDrive;
        private readonly ILogger<ServicioExcel> m_registro;
        private readonly ServicioCripto m_servicioCripto;
        private const string strFormatoEuros = "#,##0.00 €;[Red]-#,##0.00 €";
        private static readonly XLColor colorCabecera = XLColor.FromHtml("#1e1b4b");
        private static readonly XLColor colorTotal = XLColor.FromHtml("#eef2ff");

        public ServicioExcel(IConfiguration configuracion, IWebHostEnvironment entorno, ServicioCripto servicioCripto, ILogger<ServicioExcel> registro)
        {
            m_registro = registro;
            m_strCarpetaDrive = configuracion["Excel:strCarpetaDrive"] ?? "";
            m_servicioCripto = servicioCripto;
            string strCarpeta = configuracion["Excel:strCarpeta"] ?? "..\\Excel";
            m_strCarpeta = Path.GetFullPath(Path.Combine(entorno.ContentRootPath, strCarpeta));
            Directory.CreateDirectory(m_strCarpeta);
        }

        public string strCarpeta => m_strCarpeta;
        public string strRutaUltimo => Path.Combine(m_strCarpeta, "MisFinanzas.xlsx");

        // Comentario: Ruta del duplicado de un mes (MisFinanzas_2026-12.xlsx).
        public string FuncionRutaMes(DateTime dtMes) => Path.Combine(m_strCarpeta, $"MisFinanzas_{dtMes:yyyy-MM}.xlsx");

        public DateTime? FuncionFechaUltimoExcel() => File.Exists(strRutaUltimo) ? File.GetLastWriteTime(strRutaUltimo) : null;

        // Comentario: Crea el Excel con todo y devuelve la ruta del fichero del mes actual.
        public string FuncionGenerar()
        {
            ServicioGastos servicioGastos = new();
            ServicioIngresos servicioIngresos = new();
            ServicioPatrimonio servicioPatrimonio = new();

            List<Gasto> lstGastos = servicioGastos.FuncionObtenerTodos();
            List<Ingreso> lstIngresos = servicioIngresos.FuncionObtener(0);
            List<Sueldo> lstSueldos = servicioIngresos.FuncionSueldos();
            List<FotoPatrimonio> lstFotos = servicioPatrimonio.FuncionFotos();
            List<MonedaCripto> lstMonedas = m_servicioCripto.FuncionObtener();
            // Comentario: el resumen usa la última foto con las criptos a precio actual; el historial no se toca.
            FotoPatrimonio? fotoHoy = lstFotos.Count == 0 ? null : ServicioCripto.FuncionPonerAlDia(lstFotos[^1], lstMonedas);
            List<GastoCasa> lstCasa = servicioPatrimonio.FuncionGastosCasa();

            using XLWorkbook libro = new();
            FuncionHojaResumen(libro, lstGastos, lstIngresos, fotoHoy);
            // Comentario: igual que en la web, lo invertido no cuenta como gasto y va en su propia hoja.
            List<Gasto> lstSoloGastos = lstGastos.Where(g => g.strCategoria != Catalogo.strCategoriaInversion).ToList();
            foreach (int iAnio in lstSoloGastos.Select(g => g.dtFecha.Year).Distinct().OrderDescending())
                FuncionHojaGastosAnio(libro, iAnio, lstSoloGastos.Where(g => g.dtFecha.Year == iAnio).ToList());
            FuncionHojaInversion(libro, lstGastos.Where(g => g.strCategoria == Catalogo.strCategoriaInversion).ToList());
            FuncionHojaMovimientos(libro, lstGastos);
            FuncionHojaIngresos(libro, lstIngresos, lstSueldos);
            FuncionHojaPatrimonio(libro, lstFotos);
            FuncionHojaCripto(libro, lstMonedas);
            FuncionHojaCasa(libro, servicioPatrimonio.FuncionCasas(), lstCasa);

            string strRutaMes = FuncionRutaMes(DateTime.Today);
            libro.SaveAs(strRutaMes);
            File.Copy(strRutaMes, strRutaUltimo, true);
            FuncionCopiarADrive();
            return strRutaMes;
        }

        // Comentario: Copia el último Excel a la carpeta que sube Google Drive. Si falla (disco quitado, fichero
        // abierto en Excel...) sólo se avisa en el log: el duplicado del PC ya está hecho y se reintenta cada hora.
        private void FuncionCopiarADrive()
        {
            if (m_strCarpetaDrive == "") return;
            try { File.Copy(strRutaUltimo, Path.Combine(m_strCarpetaDrive, "MisFinanzas.xlsx"), true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                m_registro.LogWarning("No se pudo copiar el Excel a la carpeta de Google Drive: {Motivo}", ex.Message);
            }
        }

        // Comentario: true si falta el duplicado de este mes, en el PC o en la carpeta de Google Drive.
        public bool FuncionFaltaDuplicadoDelMes()
        {
            if (!File.Exists(FuncionRutaMes(DateTime.Today))) return true;
            if (m_strCarpetaDrive == "") return false;
            // Comentario: si el fichero no existe, GetLastWriteTime devuelve el año 1601 y también cuenta como que falta.
            DateTime dtPrimeroDeMes = new(DateTime.Today.Year, DateTime.Today.Month, 1);
            return File.GetLastWriteTime(Path.Combine(m_strCarpetaDrive, "MisFinanzas.xlsx")) < dtPrimeroDeMes;
        }

        // ================= Hojas =================

        private static void FuncionHojaResumen(XLWorkbook libro, List<Gasto> lstGastos, List<Ingreso> lstIngresos, FotoPatrimonio? fotoUltima)
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Resumen");
            hoja.Cell("A1").Value = "Mis Finanzas";
            hoja.Cell("A1").Style.Font.SetBold().Font.SetFontSize(20).Font.SetFontColor(colorCabecera);
            hoja.Cell("A2").Value = $"Duplicado generado el {DateTime.Now:dd/MM/yyyy HH:mm}";
            hoja.Cell("A2").Style.Font.SetFontColor(XLColor.Gray);

            if (fotoUltima != null)
            {
                hoja.Cell("A4").Value = "Patrimonio neto";
                hoja.Cell("B4").Value = fotoUltima.decNeto;
                hoja.Cell("C4").Value = $"a {fotoUltima.dtFecha:dd/MM/yyyy}";
                hoja.Cell("B4").Style.NumberFormat.Format = strFormatoEuros;
                hoja.Range("A4:B4").Style.Font.SetBold().Font.SetFontSize(14);
            }

            string[] arrCabecera = { "Año", "Ingresos netos", "Gastos", "Ahorro real", "% ahorro", "Invertido (aparte)", "Meses con gastos", "Ingresos de esos meses" };
            FuncionCabecera(hoja, 6, arrCabecera);
            int iFila = 7;
            List<int> lstAnios = lstGastos.Select(g => g.dtFecha.Year).Union(lstIngresos.Select(i => i.iAnio)).Distinct().OrderDescending().ToList();
            foreach (int iAnio in lstAnios)
            {
                decimal decIngresos = lstIngresos.Where(i => i.iAnio == iAnio).Sum(i => i.decNeto);
                decimal decGastos = lstGastos.Where(g => g.dtFecha.Year == iAnio && g.strCategoria != Catalogo.strCategoriaInversion).Sum(g => g.decImporte);
                decimal decInversion = lstGastos.Where(g => g.dtFecha.Year == iAnio && g.strCategoria == Catalogo.strCategoriaInversion).Sum(g => g.decImporte);
                hoja.Cell(iFila, 1).Value = iAnio;
                hoja.Cell(iFila, 2).Value = decIngresos;
                hoja.Cell(iFila, 3).Value = decGastos;
                // Comentario: el ahorro sólo compara los meses que tienen gastos apuntados; si no, saldría inflado.
                HashSet<int> setMeses = lstGastos.Where(g => g.dtFecha.Year == iAnio && g.strCategoria != Catalogo.strCategoriaInversion).Select(g => g.dtFecha.Month).ToHashSet();
                hoja.Cell(iFila, 7).Value = setMeses.Count;
                hoja.Cell(iFila, 8).Value = lstIngresos.Where(i => i.iAnio == iAnio && setMeses.Contains(i.iMes)).Sum(i => i.decNeto);
                hoja.Cell(iFila, 4).FormulaA1 = $"H{iFila}-C{iFila}";
                hoja.Cell(iFila, 5).FormulaA1 = $"IF(H{iFila}=0,0,D{iFila}/H{iFila})";
                hoja.Cell(iFila, 6).Value = decInversion;
                iFila++;
            }
            hoja.Range(7, 2, iFila - 1, 4).Style.NumberFormat.Format = strFormatoEuros;
            hoja.Range(7, 6, iFila - 1, 6).Style.NumberFormat.Format = strFormatoEuros;
            hoja.Range(7, 8, iFila - 1, 8).Style.NumberFormat.Format = strFormatoEuros;
            hoja.Range(7, 5, iFila - 1, 5).Style.NumberFormat.Format = "0.0%";
            if (iFila > 7) hoja.Range(7, 4, iFila - 1, 4).AddConditionalFormat().DataBar(XLColor.FromHtml("#10b981"));
            FuncionBordes(hoja.Range(6, 1, Math.Max(iFila - 1, 6), arrCabecera.Length));
            hoja.Cell(iFila + 1, 1).Value = "Ahorro real = ingresos de los meses con gastos apuntados − gastos. Lo invertido (fondos, cripto...) no se resta porque sigue siendo tuyo.";
            hoja.Cell(iFila + 1, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.Gray);
            hoja.Columns().AdjustToContents();
            hoja.Column(1).Width = 18;
            // Comentario: ancho fijo para que el patrimonio, en letra grande, no salga como ####.
            hoja.Column(2).Width = 24;
        }

        // Comentario: Categorías en filas y meses en columnas, con colores según lo gastado.
        private static void FuncionHojaGastosAnio(XLWorkbook libro, int iAnio, List<Gasto> lstGastos)
        {
            IXLWorksheet hoja = libro.Worksheets.Add($"Gastos {iAnio}");
            hoja.Cell("A1").Value = $"Gastos {iAnio} por categoría y mes";
            hoja.Cell("A1").Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(colorCabecera);

            List<string> lstCabecera = new() { "Categoría" };
            lstCabecera.AddRange(Catalogo.arrMesesCortos.Skip(1));
            lstCabecera.Add("Total");
            FuncionCabecera(hoja, 3, lstCabecera.ToArray());

            List<string> lstCategorias = lstGastos.GroupBy(g => g.strCategoria).OrderByDescending(g => g.Sum(x => x.decImporte)).Select(g => g.Key).ToList();
            int iFila = 4;
            foreach (string strCategoria in lstCategorias)
            {
                hoja.Cell(iFila, 1).Value = strCategoria;
                hoja.Cell(iFila, 1).Style.Font.SetFontColor(XLColor.FromHtml(Catalogo.FuncionColorCategoria(strCategoria))).Font.SetBold();
                for (int iMes = 1; iMes <= 12; iMes++)
                {
                    decimal decTotal = lstGastos.Where(g => g.strCategoria == strCategoria && g.dtFecha.Month == iMes).Sum(g => g.decImporte);
                    if (decTotal != 0) hoja.Cell(iFila, iMes + 1).Value = decTotal;
                }
                hoja.Cell(iFila, 14).FormulaA1 = $"SUM(B{iFila}:M{iFila})";
                iFila++;
            }
            hoja.Cell(iFila, 1).Value = "TOTAL";
            for (int iCol = 2; iCol <= 14; iCol++)
                hoja.Cell(iFila, iCol).FormulaA1 = $"SUM({hoja.Cell(4, iCol).Address}:{hoja.Cell(iFila - 1, iCol).Address})";
            hoja.Range(iFila, 1, iFila, 14).Style.Font.SetBold().Fill.SetBackgroundColor(colorTotal);
            hoja.Range(4, 2, iFila, 14).Style.NumberFormat.Format = "#,##0 €";
            if (iFila > 4)
                hoja.Range(4, 2, iFila - 1, 13).AddConditionalFormat().ColorScale()
                    .LowestValue(XLColor.FromHtml("#ffffff")).HighestValue(XLColor.FromHtml("#fca5a5"));
            FuncionBordes(hoja.Range(3, 1, iFila, 14));

            // Comentario: debajo, fijos frente a variables.
            int iFilaFijos = iFila + 2;
            hoja.Cell(iFilaFijos, 1).Value = "Fijos";
            hoja.Cell(iFilaFijos + 1, 1).Value = "Variables";
            for (int iMes = 1; iMes <= 12; iMes++)
            {
                hoja.Cell(iFilaFijos, iMes + 1).Value = lstGastos.Where(g => g.bFijo && g.dtFecha.Month == iMes).Sum(g => g.decImporte);
                hoja.Cell(iFilaFijos + 1, iMes + 1).Value = lstGastos.Where(g => !g.bFijo && g.dtFecha.Month == iMes).Sum(g => g.decImporte);
            }
            hoja.Cell(iFilaFijos, 14).FormulaA1 = $"SUM(B{iFilaFijos}:M{iFilaFijos})";
            hoja.Cell(iFilaFijos + 1, 14).FormulaA1 = $"SUM(B{iFilaFijos + 1}:M{iFilaFijos + 1})";
            hoja.Range(iFilaFijos, 2, iFilaFijos + 1, 14).Style.NumberFormat.Format = "#,##0 €";
            hoja.Range(iFilaFijos, 1, iFilaFijos + 1, 1).Style.Font.SetBold();
            FuncionBordes(hoja.Range(iFilaFijos, 1, iFilaFijos + 1, 14));

            hoja.Column(1).Width = 24;
            hoja.Columns(2, 14).Width = 11;
            hoja.SheetView.FreezeRows(3);
        }

        // Comentario: Lo invertido, con los años en filas y los meses en columnas.
        private static void FuncionHojaInversion(XLWorkbook libro, List<Gasto> lstInversiones)
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Inversión");
            hoja.Cell("A1").Value = "Ahorro e inversión por mes";
            hoja.Cell("A1").Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(colorCabecera);
            List<string> lstCabecera = new() { "Año" };
            lstCabecera.AddRange(Catalogo.arrMesesCortos.Skip(1));
            lstCabecera.Add("Total");
            FuncionCabecera(hoja, 3, lstCabecera.ToArray());
            int iFila = 4;
            foreach (int iAnio in lstInversiones.Select(g => g.dtFecha.Year).Distinct().OrderDescending())
            {
                hoja.Cell(iFila, 1).Value = iAnio;
                for (int iMes = 1; iMes <= 12; iMes++)
                    hoja.Cell(iFila, iMes + 1).Value = lstInversiones.Where(g => g.dtFecha.Year == iAnio && g.dtFecha.Month == iMes).Sum(g => g.decImporte);
                hoja.Cell(iFila, 14).FormulaA1 = $"SUM(B{iFila}:M{iFila})";
                iFila++;
            }
            hoja.Range(4, 2, Math.Max(iFila - 1, 4), 14).Style.NumberFormat.Format = "#,##0 €";
            FuncionBordes(hoja.Range(3, 1, Math.Max(iFila - 1, 3), 14));
            hoja.Column(1).Width = 12;
            hoja.Columns(2, 14).Width = 11;
        }

        private static void FuncionHojaMovimientos(XLWorkbook libro, List<Gasto> lstGastos)
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Todos los movimientos");
            var lstFilas = lstGastos.OrderByDescending(g => g.dtFecha).Select(g => new
            {
                Fecha = g.dtFecha,
                Concepto = g.strConcepto,
                Categoría = g.strCategoria,
                Tipo = g.bFijo ? "Fijo" : "Variable",
                Importe = g.decImporte,
            }).ToList();
            IXLTable tabla = hoja.Cell("A1").InsertTable(lstFilas, "Gastos", true);
            tabla.Theme = XLTableTheme.TableStyleMedium2;
            hoja.Column(1).Style.DateFormat.Format = "dd/MM/yyyy";
            hoja.Column(5).Style.NumberFormat.Format = strFormatoEuros;
            hoja.Columns().AdjustToContents();
            hoja.SheetView.FreezeRows(1);
        }

        private static void FuncionHojaIngresos(XLWorkbook libro, List<Ingreso> lstIngresos, List<Sueldo> lstSueldos)
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Ingresos");
            hoja.Cell("A1").Value = "Ingresos netos por año y mes";
            hoja.Cell("A1").Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(colorCabecera);
            List<string> lstTipos = Catalogo.dicTiposIngreso.Keys.ToList();
            int iFila = 3;
            foreach (int iAnio in lstIngresos.Select(i => i.iAnio).Distinct().OrderDescending())
            {
                hoja.Cell(iFila, 1).Value = iAnio;
                hoja.Cell(iFila, 1).Style.Font.SetBold().Font.SetFontSize(13);
                iFila++;
                List<string> lstCabecera = new() { "Mes" };
                lstCabecera.AddRange(lstTipos.Select(t => Catalogo.dicTiposIngreso[t].strNombre));
                lstCabecera.Add("Total neto");
                lstCabecera.Add("Nómina bruta");
                FuncionCabecera(hoja, iFila, lstCabecera.ToArray());
                int iPrimera = iFila + 1;
                for (int iMes = 1; iMes <= 12; iMes++)
                {
                    iFila++;
                    hoja.Cell(iFila, 1).Value = Catalogo.arrMeses[iMes];
                    for (int iT = 0; iT < lstTipos.Count; iT++)
                    {
                        decimal decValor = lstIngresos.Where(i => i.iAnio == iAnio && i.iMes == iMes && i.strTipo == lstTipos[iT]).Sum(i => i.decNeto);
                        if (decValor != 0) hoja.Cell(iFila, iT + 2).Value = decValor;
                    }
                    hoja.Cell(iFila, lstTipos.Count + 2).FormulaA1 = $"SUM({hoja.Cell(iFila, 2).Address}:{hoja.Cell(iFila, lstTipos.Count + 1).Address})";
                    decimal decBruto = lstIngresos.Where(i => i.iAnio == iAnio && i.iMes == iMes && i.strTipo == "nomina").Sum(i => i.decBruto ?? 0);
                    if (decBruto != 0) hoja.Cell(iFila, lstTipos.Count + 3).Value = decBruto;
                }
                iFila++;
                hoja.Cell(iFila, 1).Value = "TOTAL";
                for (int iCol = 2; iCol <= lstTipos.Count + 3; iCol++)
                    hoja.Cell(iFila, iCol).FormulaA1 = $"SUM({hoja.Cell(iPrimera, iCol).Address}:{hoja.Cell(iFila - 1, iCol).Address})";
                hoja.Range(iFila, 1, iFila, lstTipos.Count + 3).Style.Font.SetBold().Fill.SetBackgroundColor(colorTotal);
                hoja.Range(iPrimera, 2, iFila, lstTipos.Count + 3).Style.NumberFormat.Format = strFormatoEuros;
                FuncionBordes(hoja.Range(iPrimera - 1, 1, iFila, lstTipos.Count + 3));
                iFila += 3;
            }

            // Comentario: historial del sueldo al lado.
            int iColSueldo = lstTipos.Count + 5;
            hoja.Cell(3, iColSueldo).Value = "Historial del sueldo";
            hoja.Cell(3, iColSueldo).Style.Font.SetBold().Font.SetFontSize(13);
            FuncionCabecera(hoja, 4, new[] { "Desde", "Bruto anual", "Neto al mes", "Pagas", "Ticket al mes" }, iColSueldo);
            int iFilaS = 5;
            foreach (Sueldo sueldo in lstSueldos)
            {
                hoja.Cell(iFilaS, iColSueldo).Value = sueldo.dtDesde;
                hoja.Cell(iFilaS, iColSueldo).Style.DateFormat.Format = "dd/MM/yyyy";
                hoja.Cell(iFilaS, iColSueldo + 1).Value = sueldo.decBrutoAnual;
                hoja.Cell(iFilaS, iColSueldo + 2).Value = sueldo.decNetoMensual;
                hoja.Cell(iFilaS, iColSueldo + 3).Value = sueldo.iPagas;
                hoja.Cell(iFilaS, iColSueldo + 4).Value = sueldo.decTicketMensual;
                iFilaS++;
            }
            hoja.Range(5, iColSueldo + 1, Math.Max(iFilaS - 1, 5), iColSueldo + 2).Style.NumberFormat.Format = strFormatoEuros;
            hoja.Range(5, iColSueldo + 4, Math.Max(iFilaS - 1, 5), iColSueldo + 4).Style.NumberFormat.Format = strFormatoEuros;
            FuncionBordes(hoja.Range(4, iColSueldo, Math.Max(iFilaS - 1, 4), iColSueldo + 4));

            // Comentario: y la lista detallada al final.
            IXLWorksheet hojaDetalle = libro.Worksheets.Add("Ingresos detalle");
            var lstFilas = lstIngresos.OrderByDescending(i => i.iAnio).ThenByDescending(i => i.iMes).Select(i => new
            {
                Año = i.iAnio,
                Mes = Catalogo.arrMeses[i.iMes],
                Tipo = Catalogo.dicTiposIngreso.TryGetValue(i.strTipo, out var tipo) ? tipo.strNombre : i.strTipo,
                Concepto = i.strConcepto,
                Neto = i.decNeto,
                Bruto = i.decBruto,
            }).ToList();
            IXLTable tabla = hojaDetalle.Cell("A1").InsertTable(lstFilas, "Ingresos", true);
            tabla.Theme = XLTableTheme.TableStyleMedium7;
            hojaDetalle.Columns(5, 6).Style.NumberFormat.Format = strFormatoEuros;
            hojaDetalle.Columns().AdjustToContents();

            hoja.Columns().AdjustToContents();
            hoja.Column(1).Width = 14;
        }

        // Comentario: Una fila por foto y una columna por cuenta, con el neto y los totales por tipo.
        private static void FuncionHojaPatrimonio(XLWorkbook libro, List<FotoPatrimonio> lstFotos)
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Patrimonio");
            hoja.Cell("A1").Value = "Evolución del patrimonio";
            hoja.Cell("A1").Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(colorCabecera);
            List<string> lstCuentas = lstFotos.SelectMany(f => f.lstLineas).GroupBy(l => l.strCuenta)
                .OrderBy(g => g.First().strTipo == "deuda" ? 1 : 0).ThenByDescending(g => g.Max(l => Math.Abs(l.decImporte))).Select(g => g.Key).ToList();
            List<string> lstCabecera = new() { "Fecha", "NETO", "Líquido" };
            lstCabecera.AddRange(lstCuentas);
            FuncionCabecera(hoja, 3, lstCabecera.ToArray());
            int iFila = 4;
            foreach (FotoPatrimonio foto in lstFotos.OrderByDescending(f => f.dtFecha))
            {
                hoja.Cell(iFila, 1).Value = foto.dtFecha;
                hoja.Cell(iFila, 2).Value = foto.decNeto;
                hoja.Cell(iFila, 3).Value = foto.decLiquido;
                for (int i = 0; i < lstCuentas.Count; i++)
                {
                    decimal decValor = foto.lstLineas.Where(l => l.strCuenta == lstCuentas[i]).Sum(l => l.decImporte);
                    if (decValor != 0) hoja.Cell(iFila, i + 4).Value = decValor;
                }
                iFila++;
            }
            hoja.Column(1).Style.DateFormat.Format = "dd/MM/yyyy";
            hoja.Range(4, 2, Math.Max(iFila - 1, 4), lstCuentas.Count + 3).Style.NumberFormat.Format = "#,##0 €;[Red]-#,##0 €";
            hoja.Range(4, 2, Math.Max(iFila - 1, 4), 2).Style.Font.SetBold().Fill.SetBackgroundColor(colorTotal);
            if (iFila > 4) hoja.Range(4, 2, iFila - 1, 2).AddConditionalFormat().DataBar(XLColor.FromHtml("#6366f1"));
            FuncionBordes(hoja.Range(3, 1, Math.Max(iFila - 1, 3), lstCuentas.Count + 3));
            hoja.Columns().AdjustToContents();
            hoja.Column(2).Width = 16;
            hoja.SheetView.FreezeRows(3);
            hoja.SheetView.FreezeColumns(1);
        }

        private static void FuncionHojaCripto(XLWorkbook libro, List<MonedaCripto> lstMonedas)
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Cartera fría");
            hoja.Cell("A1").Value = "Cartera fría de criptomonedas (lo que haya en plataformas va aparte)";
            hoja.Cell("A1").Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(colorCabecera);
            FuncionCabecera(hoja, 3, new[] { "Moneda", "Símbolo", "Cantidad", "Precio", "Valor", "Fecha del precio" });
            int iFila = 4;
            foreach (MonedaCripto moneda in lstMonedas)
            {
                hoja.Cell(iFila, 1).Value = moneda.strNombre;
                hoja.Cell(iFila, 2).Value = moneda.strSimbolo;
                hoja.Cell(iFila, 3).Value = moneda.decCantidad;
                hoja.Cell(iFila, 4).Value = moneda.decPrecio;
                hoja.Cell(iFila, 5).FormulaA1 = $"C{iFila}*D{iFila}";
                hoja.Cell(iFila, 6).Value = moneda.dtPrecio;
                iFila++;
            }
            hoja.Cell(iFila, 1).Value = "TOTAL";
            if (iFila > 4) hoja.Cell(iFila, 5).FormulaA1 = $"SUM(E4:E{iFila - 1})";
            hoja.Range(iFila, 1, iFila, 6).Style.Font.SetBold().Fill.SetBackgroundColor(colorTotal);
            hoja.Range(4, 3, iFila, 3).Style.NumberFormat.Format = "#,##0.########";
            hoja.Range(4, 4, iFila, 4).Style.NumberFormat.Format = "#,##0.00#### €";
            hoja.Range(4, 5, iFila, 5).Style.NumberFormat.Format = strFormatoEuros;
            hoja.Range(4, 6, iFila, 6).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            FuncionBordes(hoja.Range(3, 1, iFila, 6));
            hoja.Columns(1, 6).Width = 18;
        }

        private static void FuncionHojaCasa(XLWorkbook libro, List<Casa> lstCasas, List<GastoCasa> lstPagos)
        {
            IXLWorksheet hoja = libro.Worksheets.Add("Compra casa");
            hoja.Cell("A1").Value = "Gastos de la compra de casas";
            hoja.Cell("A1").Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(colorCabecera);
            // Comentario: un bloque por casa, uno debajo de otro, cada uno con su total.
            int iFila = 3;
            foreach (Casa casa in lstCasas)
            {
                int iCabecera = iFila;
                FuncionCabecera(hoja, iCabecera, new[] { casa.strNombre, "Importe" });
                iFila++;
                foreach (GastoCasa gasto in lstPagos.Where(g => g.iCasaId == casa.iId))
                {
                    hoja.Cell(iFila, 1).Value = gasto.strConcepto;
                    hoja.Cell(iFila, 2).Value = gasto.decImporte;
                    iFila++;
                }
                bool bHayPagos = iFila > iCabecera + 1;
                hoja.Cell(iFila, 1).Value = "TOTAL";
                if (bHayPagos)
                {
                    hoja.Cell(iFila, 2).FormulaA1 = $"SUM(B{iCabecera + 1}:B{iFila - 1})";
                    hoja.Range(iCabecera + 1, 2, iFila - 1, 2).AddConditionalFormat().DataBar(XLColor.FromHtml("#8b5cf6"));
                }
                else hoja.Cell(iFila, 2).Value = 0;
                hoja.Range(iFila, 1, iFila, 2).Style.Font.SetBold().Fill.SetBackgroundColor(colorTotal);
                hoja.Range(iCabecera + 1, 2, iFila, 2).Style.NumberFormat.Format = strFormatoEuros;
                FuncionBordes(hoja.Range(iCabecera, 1, iFila, 2));
                iFila += 2;
            }
            hoja.Column(1).Width = 42;
            hoja.Column(2).Width = 16;
        }

        // ================= Ayudas de formato =================

        private static void FuncionCabecera(IXLWorksheet hoja, int iFila, string[] arrTextos, int iColumnaInicio = 1)
        {
            for (int i = 0; i < arrTextos.Length; i++)
                hoja.Cell(iFila, iColumnaInicio + i).Value = arrTextos[i];
            IXLRange rango = hoja.Range(iFila, iColumnaInicio, iFila, iColumnaInicio + arrTextos.Length - 1);
            rango.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(colorCabecera);
            rango.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        }

        private static void FuncionBordes(IXLRange rango)
        {
            rango.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorder(XLBorderStyleValues.Hair);
            rango.Style.Border.SetOutsideBorderColor(XLColor.FromHtml("#c7d2fe")).Border.SetInsideBorderColor(XLColor.FromHtml("#e0e7ff"));
        }
    }
}
