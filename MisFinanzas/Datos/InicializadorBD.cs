namespace MisFinanzas.Datos
{
    // Comentario: Al arrancar crea las tablas que falten ejecutando Datos/esquema.sql.
    public static class InicializadorBD
    {
        public static void FuncionCrearTablas(string strRutaContenido)
        {
            string strEsquema = File.ReadAllText(Path.Combine(strRutaContenido, "Datos", "esquema.sql"));
            using AccesoBD accesoBD = new();
            // Comentario: Se separa por ';' y se quitan las líneas de comentario.
            foreach (string strSentencia in strEsquema.Split(';'))
            {
                string strLimpia = string.Join("\n", strSentencia.Split('\n').Where(l => !l.TrimStart().StartsWith("--"))).Trim();
                if (strLimpia.Length > 0) accesoBD.EjecutarSQL(strLimpia);
            }
            // Comentario: Los pagos de antes (y los que carga el importador) son de la casa 1, la del Excel.
            if (Convert.ToInt32(accesoBD.ObtenerValor("select count(*) from casas")) == 0)
                accesoBD.EjecutarSQL("insert into casas (id, nombre) values (1, 'Mi casa')");
            if (Convert.ToInt32(accesoBD.ObtenerValor("select count(*) from information_schema.columns where table_schema = database() and table_name = 'compra_casa' and column_name = 'casa_id'")) == 0)
                accesoBD.EjecutarSQL("alter table compra_casa add column casa_id int not null default 1");
            // Comentario: último día en que se paga un gasto fijo.
            if (Convert.ToInt32(accesoBD.ObtenerValor("select count(*) from information_schema.columns where table_schema = database() and table_name = 'gastos' and column_name = 'fijo_hasta'")) == 0)
                accesoBD.EjecutarSQL("alter table gastos add column fijo_hasta date null after fijo");
            // Comentario: préstamo al que pertenece el pago.
            if (Convert.ToInt32(accesoBD.ObtenerValor("select count(*) from information_schema.columns where table_schema = database() and table_name = 'gastos' and column_name = 'prestamo_id'")) == 0)
                accesoBD.EjecutarSQL("alter table gastos add column prestamo_id int null after fijo_hasta");
        }
    }
}
