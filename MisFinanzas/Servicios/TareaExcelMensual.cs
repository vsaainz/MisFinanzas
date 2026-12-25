namespace MisFinanzas.Servicios
{
    // Comentario: Mientras la app está encendida, cada hora mira si ya existe el duplicado en Excel de este mes.
    // Si no existe (por ejemplo el día 1), lo genera. Así hay un Excel por mes en la carpeta Excel.
    public class TareaExcelMensual : BackgroundService
    {
        private readonly ServicioExcel m_servicioExcel;
        private readonly ServicioCripto m_servicioCripto;
        private readonly ILogger<TareaExcelMensual> m_registro;

        public TareaExcelMensual(ServicioExcel servicioExcel, ServicioCripto servicioCripto, ILogger<TareaExcelMensual> registro)
        {
            m_servicioExcel = servicioExcel;
            m_servicioCripto = servicioCripto;
            m_registro = registro;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (m_servicioExcel.FuncionFaltaDuplicadoDelMes())
                    {
                        await m_servicioCripto.FuncionActualizarAsync();
                        string strRuta = m_servicioExcel.FuncionGenerar();
                        m_registro.LogInformation("Duplicado mensual en Excel generado: {Ruta}", strRuta);
                    }
                }
                catch (Exception ex)
                {
                    m_registro.LogError(ex, "No se pudo generar el duplicado mensual en Excel");
                }
                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
        }
    }
}
