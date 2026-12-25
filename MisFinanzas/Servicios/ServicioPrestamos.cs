using System.Data;
using MisFinanzas.Datos;
using MisFinanzas.Modelos;

namespace MisFinanzas.Servicios
{
    // Comentario: Préstamos que se van devolviendo. Cada pago es un gasto normal enlazado con gastos.prestamo_id,
    // así sale en su mes y no hay que apuntarlo dos veces.
    public class ServicioPrestamos
    {
        public List<Prestamo> FuncionObtener()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbPrestamos = accesoBD.ObtenerDataTable("select * from prestamos order by id");
            DataTable dtbPagos = accesoBD.ObtenerDataTable("select id, prestamo_id, fecha, dia_exacto, concepto, importe from gastos where prestamo_id is not null order by fecha, id");
            List<PagoPrestamo> lstPagos = dtbPagos.Rows.Cast<DataRow>().Select(f => new PagoPrestamo
            {
                iGastoId = AccesoBD.FuncionLeerEntero(f, "id"),
                iPrestamoId = AccesoBD.FuncionLeerEntero(f, "prestamo_id"),
                dtFecha = AccesoBD.FuncionLeerFecha(f, "fecha") ?? DateTime.Today,
                bDiaExacto = AccesoBD.FuncionLeerBool(f, "dia_exacto"),
                decImporte = AccesoBD.FuncionLeerDecimal(f, "importe"),
            }).ToList();
            return dtbPrestamos.Rows.Cast<DataRow>().Select(f =>
            {
                int iId = AccesoBD.FuncionLeerEntero(f, "id");
                return new Prestamo
                {
                    iId = iId,
                    strNombre = AccesoBD.FuncionLeerTexto(f, "nombre"),
                    strAQuien = AccesoBD.FuncionLeerTexto(f, "a_quien"),
                    decTotal = AccesoBD.FuncionLeerDecimal(f, "total"),
                    strCategoria = AccesoBD.FuncionLeerTexto(f, "categoria"),
                    lstPagos = lstPagos.Where(p => p.iPrestamoId == iId).ToList(),
                };
            }).ToList();
        }

        public void FuncionGuardar(Prestamo prestamo)
        {
            string strNombre = AccesoBD.FuncionEscapar(prestamo.strNombre.Trim());
            string strAQuien = AccesoBD.FuncionEscapar(prestamo.strAQuien.Trim());
            string strCategoria = AccesoBD.FuncionEscapar(prestamo.strCategoria);
            string strTotal = AccesoBD.FuncionDecimal(prestamo.decTotal);
            using AccesoBD accesoBD = new();
            if (prestamo.iId == 0)
                prestamo.iId = accesoBD.EjecutarInsertar($"insert into prestamos (nombre, a_quien, total, categoria) values ('{strNombre}', '{strAQuien}', {strTotal}, '{strCategoria}')");
            else
                accesoBD.EjecutarSQL($"update prestamos set nombre = '{strNombre}', a_quien = '{strAQuien}', total = {strTotal}, categoria = '{strCategoria}' where id = {prestamo.iId}");
        }

        // Comentario: Quita el préstamo. Los pagos hechos se quedan como gastos sueltos.
        public void FuncionBorrar(int iId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"update gastos set prestamo_id = null where prestamo_id = {iId}");
            accesoBD.EjecutarSQL($"delete from prestamos where id = {iId}");
        }

        // Comentario: Apunta un pago: crea el gasto de ese día y lo enlaza con el préstamo.
        public void FuncionPagar(Prestamo prestamo, DateTime dtFecha, decimal decImporte)
        {
            string strConcepto = AccesoBD.FuncionEscapar($"Pago {prestamo.strNombre}" + (prestamo.strAQuien == "" ? "" : $" ({prestamo.strAQuien})"));
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarInsertar("insert into gastos (fecha, dia_exacto, concepto, importe, categoria, fijo, prestamo_id, origen) values " +
                $"('{dtFecha:yyyy-MM-dd}', 1, '{strConcepto}', {AccesoBD.FuncionDecimal(decImporte)}, '{AccesoBD.FuncionEscapar(prestamo.strCategoria)}', 0, {prestamo.iId}, 'app')");
        }

        // Comentario: Borra un pago, y con él su gasto.
        public void FuncionBorrarPago(int iGastoId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"delete from gastos where id = {iGastoId} and prestamo_id is not null");
        }
    }
}
