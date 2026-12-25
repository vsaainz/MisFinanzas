using System.Data;
using MisFinanzas.Datos;
using MisFinanzas.Modelos;

namespace MisFinanzas.Servicios
{
    // Comentario: Fotos del patrimonio (una por fecha) con sus cuentas, y los gastos de la compra de la casa.
    public class ServicioPatrimonio
    {
        // Comentario: Todas las fotos de la más antigua a la más nueva, con sus líneas.
        public List<FotoPatrimonio> FuncionFotos()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbFotos = accesoBD.ObtenerDataTable("select * from patrimonio_fotos order by fecha, id");
            DataTable dtbLineas = accesoBD.ObtenerDataTable("select * from patrimonio_lineas order by id");
            Dictionary<int, FotoPatrimonio> dicFotos = new();
            List<FotoPatrimonio> lstFotos = new();
            foreach (DataRow fila in dtbFotos.Rows)
            {
                FotoPatrimonio foto = new()
                {
                    iId = AccesoBD.FuncionLeerEntero(fila, "id"),
                    dtFecha = AccesoBD.FuncionLeerFecha(fila, "fecha") ?? DateTime.Today,
                    strNota = AccesoBD.FuncionLeerTexto(fila, "nota"),
                };
                dicFotos[foto.iId] = foto;
                lstFotos.Add(foto);
            }
            foreach (DataRow fila in dtbLineas.Rows)
            {
                int iIdFoto = AccesoBD.FuncionLeerEntero(fila, "id_foto");
                if (!dicFotos.TryGetValue(iIdFoto, out FotoPatrimonio? foto)) continue;
                foto.lstLineas.Add(new LineaPatrimonio
                {
                    iId = AccesoBD.FuncionLeerEntero(fila, "id"),
                    strCuenta = AccesoBD.FuncionLeerTexto(fila, "cuenta"),
                    strTipo = AccesoBD.FuncionLeerTexto(fila, "tipo"),
                    decImporte = AccesoBD.FuncionLeerDecimal(fila, "importe"),
                });
            }
            return lstFotos;
        }

        // Comentario: Guarda una foto nueva o cambia una existente (se rehacen sus líneas).
        public void FuncionGuardarFoto(FotoPatrimonio foto)
        {
            using AccesoBD accesoBD = new();
            if (foto.iId == 0)
                foto.iId = accesoBD.EjecutarInsertar(
                    $"insert into patrimonio_fotos (fecha, nota, origen) values ('{foto.dtFecha:yyyy-MM-dd}', {AccesoBD.FuncionTextoONulo(foto.strNota)}, 'app')");
            else
            {
                accesoBD.EjecutarSQL($"update patrimonio_fotos set fecha = '{foto.dtFecha:yyyy-MM-dd}', nota = {AccesoBD.FuncionTextoONulo(foto.strNota)} where id = {foto.iId}");
                accesoBD.EjecutarSQL($"delete from patrimonio_lineas where id_foto = {foto.iId}");
            }
            foreach (LineaPatrimonio linea in foto.lstLineas.Where(l => !string.IsNullOrWhiteSpace(l.strCuenta)))
            {
                // Comentario: la deuda siempre se guarda en negativo.
                decimal decImporte = linea.strTipo == "deuda" ? -Math.Abs(linea.decImporte) : linea.decImporte;
                accesoBD.EjecutarSQL(
                    $"insert into patrimonio_lineas (id_foto, cuenta, tipo, importe) values ({foto.iId}, " +
                    $"'{AccesoBD.FuncionEscapar(linea.strCuenta.Trim())}', '{AccesoBD.FuncionEscapar(linea.strTipo)}', {AccesoBD.FuncionDecimal(decImporte)})");
            }
        }

        public void FuncionBorrarFoto(int iId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"delete from patrimonio_lineas where id_foto = {iId}");
            accesoBD.EjecutarSQL($"delete from patrimonio_fotos where id = {iId}");
        }

        // ================= Compra de la casa =================

        public List<Casa> FuncionCasas()
        {
            using AccesoBD accesoBD = new();
            return accesoBD.ObtenerDataTable("select * from casas order by id").Rows.Cast<DataRow>().Select(fila => new Casa
            {
                iId = AccesoBD.FuncionLeerEntero(fila, "id"),
                strNombre = AccesoBD.FuncionLeerTexto(fila, "nombre"),
            }).ToList();
        }

        public void FuncionGuardarCasa(Casa casa)
        {
            string strNombre = AccesoBD.FuncionEscapar(casa.strNombre.Trim());
            using AccesoBD accesoBD = new();
            if (casa.iId == 0) casa.iId = accesoBD.EjecutarInsertar($"insert into casas (nombre) values ('{strNombre}')");
            else accesoBD.EjecutarSQL($"update casas set nombre = '{strNombre}' where id = {casa.iId}");
        }

        // Comentario: Sólo borra casas sin pagos, para no perder datos por un clic.
        public bool FuncionBorrarCasa(int iId)
        {
            using AccesoBD accesoBD = new();
            return accesoBD.EjecutarSQL($"delete from casas where id = {iId} and not exists (select 1 from compra_casa where casa_id = {iId})") > 0;
        }

        // Comentario: Pagos de todas las casas (cada uno lleva su iCasaId).
        public List<GastoCasa> FuncionGastosCasa()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select * from compra_casa order by orden, id");
            return dtbDatos.Rows.Cast<DataRow>().Select(fila => new GastoCasa
            {
                iId = AccesoBD.FuncionLeerEntero(fila, "id"),
                iCasaId = AccesoBD.FuncionLeerEntero(fila, "casa_id"),
                strConcepto = AccesoBD.FuncionLeerTexto(fila, "concepto"),
                decImporte = AccesoBD.FuncionLeerDecimal(fila, "importe"),
                iOrden = AccesoBD.FuncionLeerEntero(fila, "orden"),
            }).ToList();
        }

        public void FuncionGuardarGastoCasa(GastoCasa gasto)
        {
            string strConcepto = AccesoBD.FuncionEscapar(gasto.strConcepto.Trim());
            using AccesoBD accesoBD = new();
            if (gasto.iId == 0)
            {
                object? oOrden = accesoBD.ObtenerValor("select coalesce(max(orden), 0) + 1 from compra_casa");
                gasto.iId = accesoBD.EjecutarInsertar(
                    $"insert into compra_casa (concepto, importe, orden, casa_id, origen) values ('{strConcepto}', {AccesoBD.FuncionDecimal(gasto.decImporte)}, {Convert.ToInt32(oOrden)}, {gasto.iCasaId}, 'app')");
            }
            else
                accesoBD.EjecutarSQL($"update compra_casa set concepto = '{strConcepto}', importe = {AccesoBD.FuncionDecimal(gasto.decImporte)} where id = {gasto.iId}");
        }

        public void FuncionBorrarGastoCasa(int iId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"delete from compra_casa where id = {iId}");
        }
    }
}
