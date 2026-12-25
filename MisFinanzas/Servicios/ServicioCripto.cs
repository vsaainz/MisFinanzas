using System.Data;
using System.Globalization;
using System.Text.Json;
using MisFinanzas.Datos;
using MisFinanzas.Modelos;

namespace MisFinanzas.Servicios
{
    // Comentario: Cartera fría de criptomonedas. Los precios salen de CoinGecko (gratis y sin clave).
    // Sólo se le pregunta el precio de cada moneda: las cantidades nunca salen de este PC.
    public class ServicioCripto
    {
        // Comentario: nombre de la cuenta del patrimonio cuyo valor es el de esta cartera.
        public const string strCuenta = "Criptos";
        private const int iMinutosEntreConsultas = 5;
        private const string strUrlApi = "https://api.coingecko.com/api/v3/";
        private readonly SemaphoreSlim m_turno = new(1, 1);
        private readonly HttpClient m_cliente = new() { Timeout = TimeSpan.FromSeconds(8) };
        private readonly ILogger<ServicioCripto> m_registro;
        private DateTime m_dtUltimaConsulta = DateTime.MinValue;
        private readonly SemaphoreSlim m_turnoHistoria = new(1, 1);
        private DateTime m_dtUltimaHistoria = DateTime.MinValue;

        public ServicioCripto(ILogger<ServicioCripto> registro)
        {
            m_registro = registro;
            m_cliente.DefaultRequestHeaders.UserAgent.ParseAdd("app-local/1.0");
        }

        // Comentario: Las monedas con el último precio guardado, sin consultar internet.
        public List<MonedaCripto> FuncionObtener()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select * from cartera_cripto order by cantidad * coalesce(precio_eur, 0) desc, id");
            return dtbDatos.Rows.Cast<DataRow>().Select(fila => new MonedaCripto
            {
                iId = AccesoBD.FuncionLeerEntero(fila, "id"),
                strNombre = AccesoBD.FuncionLeerTexto(fila, "nombre"),
                strSimbolo = AccesoBD.FuncionLeerTexto(fila, "simbolo"),
                strIdApi = AccesoBD.FuncionLeerTexto(fila, "id_api"),
                decCantidad = AccesoBD.FuncionLeerDecimal(fila, "cantidad"),
                decPrecio = fila["precio_eur"] == DBNull.Value ? null : AccesoBD.FuncionLeerDecimal(fila, "precio_eur"),
                decCambio24h = fila["cambio_24h"] == DBNull.Value ? null : AccesoBD.FuncionLeerDecimal(fila, "cambio_24h"),
                dtPrecio = AccesoBD.FuncionLeerFecha(fila, "fecha_precio"),
            }).ToList();
        }

        // Comentario: Actualiza los precios (como mucho cada 5 minutos) y devuelve las monedas.
        // Si falla internet se devuelven los últimos precios guardados, con su fecha.
        public async Task<List<MonedaCripto>> FuncionActualizarAsync(bool bForzar = false)
        {
            await m_turno.WaitAsync();
            try
            {
                List<MonedaCripto> lstMonedas = FuncionObtener();
                bool bToca = bForzar || DateTime.Now - m_dtUltimaConsulta > TimeSpan.FromMinutes(iMinutosEntreConsultas);
                if (lstMonedas.Count == 0 || !bToca) return lstMonedas;
                // Comentario: se apunta antes de llamar para no insistir en cada visita si el servicio falla.
                m_dtUltimaConsulta = DateTime.Now;
                string strIds = Uri.EscapeDataString(string.Join(",", lstMonedas.Select(m => m.strIdApi)));
                using JsonDocument json = JsonDocument.Parse(await m_cliente.GetStringAsync(
                    $"{strUrlApi}simple/price?ids={strIds}&vs_currencies=eur&include_24hr_change=true&include_last_updated_at=true&precision=full"));
                using AccesoBD accesoBD = new();
                foreach (MonedaCripto moneda in lstMonedas)
                {
                    if (!json.RootElement.TryGetProperty(moneda.strIdApi, out JsonElement dato)) continue;
                    if (!dato.TryGetProperty("eur", out JsonElement precio) || precio.ValueKind != JsonValueKind.Number) continue;
                    decimal decPrecio = (decimal)precio.GetDouble();
                    string strCambio = dato.TryGetProperty("eur_24h_change", out JsonElement cambio) && cambio.ValueKind == JsonValueKind.Number
                        ? cambio.GetDouble().ToString("0.####", CultureInfo.InvariantCulture) : "NULL";
                    DateTime dtPrecio = dato.TryGetProperty("last_updated_at", out JsonElement fecha) && fecha.ValueKind == JsonValueKind.Number
                        ? DateTimeOffset.FromUnixTimeSeconds(fecha.GetInt64()).LocalDateTime : DateTime.Now;
                    accesoBD.EjecutarSQL($"update cartera_cripto set precio_eur = {AccesoBD.FuncionDecimal(decPrecio)}, cambio_24h = {strCambio}, " +
                                         $"fecha_precio = {AccesoBD.FuncionFecha(dtPrecio)} where id = {moneda.iId}");
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                m_registro.LogWarning("No se han podido actualizar los precios de las criptos: {Motivo}", ex.Message);
            }
            finally { m_turno.Release(); }
            return FuncionObtener();
        }

        // Comentario: Valor de la cartera fría de cada día, hasta ayer. Los días que falten del último año se calculan
        // con las cantidades de ahora y el precio de ese día. Si falla internet se devuelve lo que haya guardado.
        public async Task<SortedDictionary<DateTime, decimal>> FuncionHistoriaAsync()
        {
            await m_turnoHistoria.WaitAsync();
            try
            {
                List<MonedaCripto> lstMonedas = FuncionObtener();
                SortedDictionary<DateTime, decimal> dicGuardada = FuncionHistoriaGuardada();
                // Comentario: CoinGecko da gratis los últimos 365 días. Como mucho se pregunta una vez por hora.
                List<DateTime> lstFaltan = Enumerable.Range(1, 364).Select(i => DateTime.Today.AddDays(-i)).Where(d => !dicGuardada.ContainsKey(d)).ToList();
                if (lstMonedas.Count == 0 || lstFaltan.Count == 0 || DateTime.Now - m_dtUltimaHistoria < TimeSpan.FromHours(1)) return dicGuardada;
                m_dtUltimaHistoria = DateTime.Now;
                Dictionary<DateTime, decimal>[] arrPrecios = await Task.WhenAll(lstMonedas.Select(m => FuncionPreciosPorDiaAsync(m.strIdApi)));
                // Comentario: sólo se guardan los días con precio de todas las monedas.
                List<string> lstValores = lstFaltan.Where(d => arrPrecios.All(p => p.ContainsKey(d))).Select(d =>
                {
                    decimal decValor = lstMonedas.Select((m, i) => m.decCantidad * arrPrecios[i][d]).Sum();
                    return $"('{d:yyyy-MM-dd}', {AccesoBD.FuncionDecimal(Math.Round(decValor, 2))})";
                }).ToList();
                if (lstValores.Count > 0)
                {
                    using AccesoBD accesoBD = new();
                    accesoBD.EjecutarSQL("insert ignore into cartera_historia (fecha, valor) values " + string.Join(", ", lstValores));
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                m_registro.LogWarning("No se ha podido completar la historia de la cartera fría: {Motivo}", ex.Message);
            }
            finally { m_turnoHistoria.Release(); }
            return FuncionHistoriaGuardada();
        }

        private static SortedDictionary<DateTime, decimal> FuncionHistoriaGuardada()
        {
            using AccesoBD accesoBD = new();
            DataTable dtbDatos = accesoBD.ObtenerDataTable("select fecha, valor from cartera_historia order by fecha");
            return new(dtbDatos.Rows.Cast<DataRow>().ToDictionary(f => Convert.ToDateTime(f["fecha"]).Date, f => AccesoBD.FuncionLeerDecimal(f, "valor")));
        }

        private async Task<Dictionary<DateTime, decimal>> FuncionPreciosPorDiaAsync(string strIdApi)
        {
            using JsonDocument json = JsonDocument.Parse(await m_cliente.GetStringAsync(
                $"{strUrlApi}coins/{Uri.EscapeDataString(strIdApi)}/market_chart?vs_currency=eur&days=365&interval=daily"));
            Dictionary<DateTime, decimal> dicPrecios = new();
            if (!json.RootElement.TryGetProperty("prices", out JsonElement precios)) return dicPrecios;
            foreach (JsonElement punto in precios.EnumerateArray())
                if (punto[1].ValueKind == JsonValueKind.Number)
                    dicPrecios.TryAdd(DateTimeOffset.FromUnixTimeMilliseconds((long)punto[0].GetDouble()).UtcDateTime.Date, (decimal)punto[1].GetDouble());
            return dicPrecios;
        }

        // Comentario: Pone el valor actual de la cartera en la línea "Criptos" de una foto, sin tocar la guardada.
        // Si falta el precio de alguna moneda no se cambia nada, para no enseñar un patrimonio falso.
        public static FotoPatrimonio FuncionPonerAlDia(FotoPatrimonio foto, List<MonedaCripto> lstMonedas)
        {
            FotoPatrimonio copia = new()
            {
                dtFecha = foto.dtFecha,
                lstLineas = foto.lstLineas.Select(l => new LineaPatrimonio { strCuenta = l.strCuenta, strTipo = l.strTipo, decImporte = l.decImporte }).ToList(),
            };
            if (lstMonedas.Count == 0 || lstMonedas.Any(m => m.decPrecio == null)) return copia;
            LineaPatrimonio? linea = copia.lstLineas.FirstOrDefault(l => l.strCuenta.Equals(strCuenta, StringComparison.OrdinalIgnoreCase));
            if (linea == null) copia.lstLineas.Add(linea = new LineaPatrimonio { strCuenta = strCuenta, strTipo = "cripto" });
            linea.decImporte = Math.Round(lstMonedas.Sum(m => m.decValor), 2);
            copia.dtFecha = lstMonedas.Min(m => m.dtPrecio)?.Date ?? foto.dtFecha;
            if (copia.dtFecha < foto.dtFecha) copia.dtFecha = foto.dtFecha;
            return copia;
        }

        // Comentario: Añade una moneda buscándola por su símbolo o nombre (BTC, Solana...). Devuelve el texto para enseñar.
        public async Task<string> FuncionAnadirAsync(string strBuscar, decimal decCantidad)
        {
            strBuscar = strBuscar.Trim();
            try
            {
                using JsonDocument json = JsonDocument.Parse(await m_cliente.GetStringAsync($"{strUrlApi}search?query={Uri.EscapeDataString(strBuscar)}"));
                // Comentario: vienen ordenadas por importancia; tiene que coincidir el símbolo o el nombre exacto.
                JsonElement moneda = json.RootElement.GetProperty("coins").EnumerateArray().FirstOrDefault(m =>
                    strBuscar.Equals(m.GetProperty("symbol").GetString(), StringComparison.OrdinalIgnoreCase) ||
                    strBuscar.Equals(m.GetProperty("name").GetString(), StringComparison.OrdinalIgnoreCase));
                if (moneda.ValueKind == JsonValueKind.Undefined) return $"No encuentro la moneda «{strBuscar}». Prueba con su símbolo (BTC, ETH...).";
                string strIdApi = moneda.GetProperty("id").GetString() ?? "";
                string strNombre = moneda.GetProperty("name").GetString() ?? strBuscar;
                if (FuncionObtener().Any(m => m.strIdApi == strIdApi)) return $"{strNombre} ya está en la cartera: cambia su cantidad en la tabla.";
                using (AccesoBD accesoBD = new())
                    accesoBD.EjecutarSQL($"insert into cartera_cripto (nombre, simbolo, id_api, cantidad) values ('{AccesoBD.FuncionEscapar(strNombre)}', " +
                        $"'{AccesoBD.FuncionEscapar(moneda.GetProperty("symbol").GetString())}', '{AccesoBD.FuncionEscapar(strIdApi)}', {AccesoBD.FuncionDecimal(decCantidad)})");
                await FuncionActualizarAsync(true);
                return $"Añadida: {strNombre}.";
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                return "No se ha podido consultar CoinGecko. Prueba en un minuto.";
            }
        }

        public void FuncionCambiarCantidad(MonedaCripto moneda)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"update cartera_cripto set cantidad = {AccesoBD.FuncionDecimal(moneda.decCantidad)} where id = {moneda.iId}");
        }

        public void FuncionBorrar(int iId)
        {
            using AccesoBD accesoBD = new();
            accesoBD.EjecutarSQL($"delete from cartera_cripto where id = {iId}");
        }
    }
}
