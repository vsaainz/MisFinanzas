using System.Data;
using MisFinanzas.Datos;
using MisFinanzas.Modelos;

namespace MisFinanzas.Servicios
{
    // Comentario: Leer, guardar y borrar gastos.
    public class ServicioGastos
    {
        // Comentario: Años que tienen gastos (y siempre el actual), del más nuevo al más antiguo.
        public List<int> FuncionAnios()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select distinct year(fecha) as anio from gastos order by anio desc");
            List<int> lstAnios = dtbDatos.Rows.Cast<DataRow>().Select(f => AccesoBD.FuncionLeerEntero(f, "anio")).ToList();
            if (!lstAnios.Contains(DateTime.Today.Year)) lstAnios.Insert(0, DateTime.Today.Year);
            return lstAnios;
        }

        // Comentario: Todos los gastos de un año (iMes = 0) o de un mes concreto.
        public List<Gasto> FuncionObtener(int iAnio, int iMes = 0)
        {
            string strFiltroMes = iMes > 0 ? $" and month(fecha) = {iMes}" : "";
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable(
                $"select * from gastos where year(fecha) = {iAnio}{strFiltroMes} order by fecha, id");
            return dtbDatos.Rows.Cast<DataRow>().Select(FuncionLeerGasto).ToList();
        }

        // Comentario: Todos los gastos (para el Excel).
        public List<Gasto> FuncionObtenerTodos()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select * from gastos order by fecha, id");
            return dtbDatos.Rows.Cast<DataRow>().Select(FuncionLeerGasto).ToList();
        }

        // Comentario: Todo lo que se ha apartado para ahorro e inversión.
        public List<Gasto> FuncionInversiones() => FuncionObtenerTodos().Where(g => g.strCategoria == Catalogo.strCategoriaInversion).ToList();

        // Comentario: Lista de conceptos ya usados con su categoría, para sugerir al escribir.
        public Dictionary<string, string> FuncionConceptosConocidos()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable(
                "select concepto, categoria from gastos group by concepto, categoria order by count(*) desc limit 400");
            Dictionary<string, string> dicConceptos = new(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow fila in dtbDatos.Rows)
            {
                string strConcepto = AccesoBD.FuncionLeerTexto(fila, "concepto");
                if (!dicConceptos.ContainsKey(strConcepto)) dicConceptos[strConcepto] = AccesoBD.FuncionLeerTexto(fila, "categoria");
            }
            return dicConceptos;
        }

        public void FuncionGuardar(Gasto gasto)
        {
            string strConcepto = AccesoBD.FuncionEscapar(gasto.strConcepto.Trim());
            string strCategoria = AccesoBD.FuncionEscapar(gasto.strCategoria);
            using AccesoBD accesoBD = new();
            if (gasto.iId == 0)
            {
                gasto.iId = accesoBD.EjecutarInsertar(
                    $"insert into gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, fijo_hasta, prestamo_id, origen) values " +
                    $"('{gasto.dtFecha:yyyy-MM-dd}', 1, '{strConcepto}', {AccesoBD.FuncionDecimal(gasto.decImporte)}, " +
                    $"'{strCategoria}', {(gasto.bFijo ? 1 : 0)}, {AccesoBD.FuncionFecha(gasto.dtFijoHasta)}, {AccesoBD.FuncionEnteroONulo(gasto.iPrestamoId)}, 'app')");
            }
            else
            {
                // Comentario: al editar se da por bueno el día que se ponga.
                accesoBD.EjecutarSQL(
                    $"update gastos set fecha = '{gasto.dtFecha:yyyy-MM-dd}', dia_exacto = 1, concepto = '{strConcepto}', " +
                    $"importe = {AccesoBD.FuncionDecimal(gasto.decImporte)}, categoria = '{strCategoria}', " +
                    $"fijo = {(gasto.bFijo ? 1 : 0)} where id = {gasto.iId}");
            }
        }

        public void FuncionBorrar(int iId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"delete from gastos where id = {iId}");
        }

        // Comentario: Pone (o quita, si es nula) la fecha límite de un gasto fijo en todos los meses en que está apuntado.
        public void FuncionPonerLimite(string strConcepto, DateTime? dtHasta)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"update gastos set fijo_hasta = {AccesoBD.FuncionFecha(dtHasta)} " +
                                 $"where fijo = 1 and concepto = '{AccesoBD.FuncionEscapar(strConcepto.Trim())}'");
        }

        // Comentario: Apuntes de un gasto fijo que quedan después de su fecha límite.
        public List<Gasto> FuncionPasadosDeLimite(string strConcepto, DateTime dtHasta)
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable($"select * from gastos where fijo = 1 and fecha > '{dtHasta:yyyy-MM-dd}' " +
                                                           $"and concepto = '{AccesoBD.FuncionEscapar(strConcepto.Trim())}' order by fecha");
            return dtbDatos.Rows.Cast<DataRow>().Select(FuncionLeerGasto).ToList();
        }

        // Comentario: Copia los fijos del mes anterior al mes indicado (los que aún no estén).
        // bInversion = true copia las aportaciones; false, los gastos.
        public int FuncionCopiarFijosMesAnterior(int iAnio, int iMes, bool bInversion)
        {
            DateTime dtMes = new(iAnio, iMes, 1);
            DateTime dtAnterior = dtMes.AddMonths(-1);
            List<Gasto> lstAnteriores = FuncionObtener(dtAnterior.Year, dtAnterior.Month)
                .Where(g => g.bFijo && (g.strCategoria == Catalogo.strCategoriaInversion) == bInversion).ToList();
            HashSet<string> setYaEstan = FuncionObtener(iAnio, iMes).Where(g => g.bFijo)
                .Select(g => g.strConcepto.ToUpperInvariant()).ToHashSet();
            int iCopiados = 0;
            foreach (Gasto gasto in lstAnteriores.Where(g => !setYaEstan.Contains(g.strConcepto.ToUpperInvariant())))
            {
                int iDia = Math.Min(gasto.dtFecha.Day, DateTime.DaysInMonth(iAnio, iMes));
                // Comentario: los que ya han llegado a su fecha límite no se copian.
                if (gasto.dtFijoHasta < new DateTime(iAnio, iMes, iDia)) continue;
                FuncionGuardar(new Gasto
                {
                    dtFecha = new DateTime(iAnio, iMes, iDia),
                    strConcepto = gasto.strConcepto,
                    decImporte = gasto.decImporte,
                    strCategoria = gasto.strCategoria,
                    bFijo = true,
                    dtFijoHasta = gasto.dtFijoHasta,
                    iPrestamoId = gasto.iPrestamoId,
                });
                iCopiados++;
            }
            return iCopiados;
        }

        // Comentario: Total gastado por mes de un año, sin ahorro ni inversión (12 valores, enero = índice 0).
        public decimal[] FuncionTotalesPorMes(int iAnio)
        {
            decimal[] arrTotales = new decimal[12];
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable(
                $"select month(fecha) as mes, sum(importe) as total from gastos where year(fecha) = {iAnio} and categoria <> '{Catalogo.strCategoriaInversion}' group by mes");
            foreach (DataRow fila in dtbDatos.Rows)
                arrTotales[AccesoBD.FuncionLeerEntero(fila, "mes") - 1] = AccesoBD.FuncionLeerDecimal(fila, "total");
            return arrTotales;
        }

        // Comentario: Total gastado cada año, sin ahorro ni inversión, y en cuántos meses hay gastos.
        public List<(int iAnio, decimal decTotal, int iMeses)> FuncionTotalesPorAnio()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable(
                $"select year(fecha) as anio, sum(importe) as total, count(distinct month(fecha)) as meses from gastos where categoria <> '{Catalogo.strCategoriaInversion}' group by anio order by anio");
            return dtbDatos.Rows.Cast<DataRow>().Select(f => (AccesoBD.FuncionLeerEntero(f, "anio"),
                AccesoBD.FuncionLeerDecimal(f, "total"), AccesoBD.FuncionLeerEntero(f, "meses"))).ToList();
        }

        private static Gasto FuncionLeerGasto(DataRow fila) => new()
        {
            iId = AccesoBD.FuncionLeerEntero(fila, "id"),
            dtFecha = AccesoBD.FuncionLeerFecha(fila, "fecha") ?? DateTime.Today,
            bDiaExacto = AccesoBD.FuncionLeerBool(fila, "dia_exacto"),
            strConcepto = AccesoBD.FuncionLeerTexto(fila, "concepto"),
            decImporte = AccesoBD.FuncionLeerDecimal(fila, "importe"),
            strCategoria = AccesoBD.FuncionLeerTexto(fila, "categoria"),
            bFijo = AccesoBD.FuncionLeerBool(fila, "fijo"),
            dtFijoHasta = AccesoBD.FuncionLeerFecha(fila, "fijo_hasta"),
            iPrestamoId = AccesoBD.FuncionLeerEnteroONulo(fila, "prestamo_id"),
            strOrigen = AccesoBD.FuncionLeerTexto(fila, "origen"),
        };
    }
}
