using System.Data;
using MisFinanzas.Datos;
using MisFinanzas.Modelos;

namespace MisFinanzas.Servicios
{
    // Comentario: Ingresos (nómina, bonus, alquiler, facturas...) y el historial del sueldo.
    public class ServicioIngresos
    {
        // Comentario: hasta 2025 la nómina bruta venía sin el ticket restaurante; desde esta fecha ya va dentro.
        private static readonly DateTime dtTicketDentroDelBruto = new(2026, 1, 1);

        // Comentario: Bruto de la nómina de unos ingresos, con el ticket sumado en los meses en que iba aparte.
        public static decimal FuncionBrutoNomina(IEnumerable<Ingreso> lstIngresos)
        {
            return lstIngresos.Sum(i => i.strTipo == "nomina" ? i.decBruto ?? 0
                : i.strTipo == "ticket" && new DateTime(i.iAnio, i.iMes, 1) < dtTicketDentroDelBruto ? i.decNeto : 0);
        }

        public List<int> FuncionAnios()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select distinct anio from ingresos order by anio desc");
            List<int> lstAnios = dtbDatos.Rows.Cast<DataRow>().Select(f => AccesoBD.FuncionLeerEntero(f, "anio")).ToList();
            if (!lstAnios.Contains(DateTime.Today.Year)) lstAnios.Insert(0, DateTime.Today.Year);
            return lstAnios;
        }

        // Comentario: Ingresos de un año (iAnio = 0 -> todos).
        public List<Ingreso> FuncionObtener(int iAnio)
        {
            string strFiltro = iAnio > 0 ? $"where anio = {iAnio}" : "";
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable($"select * from ingresos {strFiltro} order by anio, mes, id");
            return dtbDatos.Rows.Cast<DataRow>().Select(fila => new Ingreso
            {
                iId = AccesoBD.FuncionLeerEntero(fila, "id"),
                iAnio = AccesoBD.FuncionLeerEntero(fila, "anio"),
                iMes = AccesoBD.FuncionLeerEntero(fila, "mes"),
                strTipo = AccesoBD.FuncionLeerTexto(fila, "tipo"),
                strConcepto = AccesoBD.FuncionLeerTexto(fila, "concepto"),
                decNeto = AccesoBD.FuncionLeerDecimal(fila, "neto"),
                decBruto = fila["bruto"] == DBNull.Value ? null : AccesoBD.FuncionLeerDecimal(fila, "bruto"),
                strOrigen = AccesoBD.FuncionLeerTexto(fila, "origen"),
            }).ToList();
        }

        // Comentario: Total neto de cada año: {año: total}.
        public Dictionary<int, decimal> FuncionTotalesPorAnio()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select anio, sum(neto) as total from ingresos group by anio order by anio");
            return dtbDatos.Rows.Cast<DataRow>().ToDictionary(f => AccesoBD.FuncionLeerEntero(f, "anio"), f => AccesoBD.FuncionLeerDecimal(f, "total"));
        }

        public void FuncionGuardar(Ingreso ingreso)
        {
            string strConcepto = AccesoBD.FuncionEscapar(string.IsNullOrWhiteSpace(ingreso.strConcepto)
                ? Catalogo.dicTiposIngreso[ingreso.strTipo].strNombre : ingreso.strConcepto.Trim());
            string strBruto = ingreso.decBruto == null ? "NULL" : AccesoBD.FuncionDecimal(ingreso.decBruto.Value);
            using AccesoBD accesoBD = new();
            if (ingreso.iId == 0)
            {
                ingreso.iId = accesoBD.EjecutarInsertar(
                    $"insert into ingresos (anio, mes, tipo, concepto, neto, bruto, origen) values ({ingreso.iAnio}, {ingreso.iMes}, " +
                    $"'{AccesoBD.FuncionEscapar(ingreso.strTipo)}', '{strConcepto}', {AccesoBD.FuncionDecimal(ingreso.decNeto)}, {strBruto}, 'app')");
            }
            else
            {
                accesoBD.EjecutarSQL(
                    $"update ingresos set anio = {ingreso.iAnio}, mes = {ingreso.iMes}, tipo = '{AccesoBD.FuncionEscapar(ingreso.strTipo)}', " +
                    $"concepto = '{strConcepto}', neto = {AccesoBD.FuncionDecimal(ingreso.decNeto)}, bruto = {strBruto} where id = {ingreso.iId}");
            }
        }

        public void FuncionBorrar(int iId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"delete from ingresos where id = {iId}");
        }

        // ================= Sueldo =================

        public List<Sueldo> FuncionSueldos()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select * from sueldos order by desde desc, id desc");
            return dtbDatos.Rows.Cast<DataRow>().Select(fila => new Sueldo
            {
                iId = AccesoBD.FuncionLeerEntero(fila, "id"),
                dtDesde = AccesoBD.FuncionLeerFecha(fila, "desde") ?? DateTime.Today,
                decBrutoAnual = AccesoBD.FuncionLeerDecimal(fila, "bruto_anual"),
                decNetoMensual = AccesoBD.FuncionLeerDecimal(fila, "neto_mensual"),
                iPagas = AccesoBD.FuncionLeerEntero(fila, "pagas"),
                decTicketMensual = AccesoBD.FuncionLeerDecimal(fila, "ticket_mensual"),
                strNota = AccesoBD.FuncionLeerTexto(fila, "nota"),
            }).ToList();
        }

        // Comentario: El sueldo que vale en una fecha (el último que empezó antes o ese día).
        public Sueldo? FuncionSueldoVigente(DateTime dtFecha)
        {
            return FuncionSueldos().FirstOrDefault(s => s.dtDesde <= dtFecha);
        }

        public void FuncionGuardarSueldo(Sueldo sueldo)
        {
            using AccesoBD accesoBD = new();
            string strValores = $"'{sueldo.dtDesde:yyyy-MM-dd}', {AccesoBD.FuncionDecimal(sueldo.decBrutoAnual)}, " +
                                $"{AccesoBD.FuncionDecimal(sueldo.decNetoMensual)}, {sueldo.iPagas}, " +
                                $"{AccesoBD.FuncionDecimal(sueldo.decTicketMensual)}, {AccesoBD.FuncionTextoONulo(sueldo.strNota)}";
            if (sueldo.iId == 0)
                sueldo.iId = accesoBD.EjecutarInsertar($"insert into sueldos (desde, bruto_anual, neto_mensual, pagas, ticket_mensual, nota) values ({strValores})");
            else
                accesoBD.EjecutarSQL($"update sueldos set desde = '{sueldo.dtDesde:yyyy-MM-dd}', bruto_anual = {AccesoBD.FuncionDecimal(sueldo.decBrutoAnual)}, " +
                                     $"neto_mensual = {AccesoBD.FuncionDecimal(sueldo.decNetoMensual)}, pagas = {sueldo.iPagas}, " +
                                     $"ticket_mensual = {AccesoBD.FuncionDecimal(sueldo.decTicketMensual)}, nota = {AccesoBD.FuncionTextoONulo(sueldo.strNota)} where id = {sueldo.iId}");
        }

        public void FuncionBorrarSueldo(int iId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"delete from sueldos where id = {iId}");
        }

        // Comentario: Mete la nómina (y el ticket) de los meses de un año que aún no la tienen, hasta el mes actual,
        // con el sueldo que valía en cada mes. Devuelve cuántos meses ha rellenado.
        public int FuncionRellenarNominas(int iAnio)
        {
            List<Ingreso> lstIngresos = FuncionObtener(iAnio);
            int iMesHasta = iAnio < DateTime.Today.Year ? 12 : iAnio == DateTime.Today.Year ? DateTime.Today.Month : 0;
            int iRellenados = 0;
            for (int iMes = 1; iMes <= iMesHasta; iMes++)
            {
                if (lstIngresos.Any(i => i.iMes == iMes && i.strTipo == "nomina")) continue;
                Sueldo? sueldo = FuncionSueldoVigente(new DateTime(iAnio, iMes, 1));
                if (sueldo == null) continue;
                FuncionGuardar(new Ingreso
                {
                    iAnio = iAnio, iMes = iMes, strTipo = "nomina", strConcepto = "Nómina",
                    decNeto = sueldo.decNetoMensual,
                    decBruto = Math.Round(sueldo.decBrutoAnual / Math.Max(sueldo.iPagas, 1), 2),
                });
                if (sueldo.decTicketMensual > 0 && !lstIngresos.Any(i => i.iMes == iMes && i.strTipo == "ticket"))
                    FuncionGuardar(new Ingreso
                    {
                        iAnio = iAnio, iMes = iMes, strTipo = "ticket", strConcepto = "Ticket restaurante",
                        decNeto = sueldo.decTicketMensual, decBruto = sueldo.decTicketMensual,
                    });
                iRellenados++;
            }
            return iRellenados;
        }
    }
}
