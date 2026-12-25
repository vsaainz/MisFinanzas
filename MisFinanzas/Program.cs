using System.Globalization;
using MisFinanzas.Components;
using MisFinanzas.Datos;
using MisFinanzas.Servicios;

var builder = WebApplication.CreateBuilder(args);

// Comentario: Todo en español de España (fechas dd/MM/yyyy, euros, coma decimal).
CultureInfo culturaEspana = new("es-ES");
CultureInfo.DefaultThreadCurrentCulture = culturaEspana;
CultureInfo.DefaultThreadCurrentUICulture = culturaEspana;

// Comentario: Conexión a la MySQL de Mis Finanzas (3308) y creación de las tablas que falten.
AccesoBD.strCadenaConexion = builder.Configuration["BaseDatos:strCadenaConexion"] ?? "";
InicializadorBD.FuncionCrearTablas(builder.Environment.ContentRootPath);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddScoped<ServicioGastos>();
builder.Services.AddScoped<ServicioIngresos>();
builder.Services.AddScoped<ServicioPrestamos>();
builder.Services.AddScoped<ServicioPatrimonio>();
builder.Services.AddSingleton<ServicioExcel>();
builder.Services.AddSingleton<ServicioCripto>();
// Comentario: Cada mes genera el duplicado en Excel en la carpeta del duplicado.
builder.Services.AddHostedService<TareaExcelMensual>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();

// Comentario: Descarga el Excel con todos los datos al momento (y lo guarda también en la carpeta del duplicado).
app.MapGet("/excel/descargar", async (ServicioExcel servicioExcel, ServicioCripto servicioCripto) =>
{
    await servicioCripto.FuncionActualizarAsync();
    string strRuta = servicioExcel.FuncionGenerar();
    return Results.File(File.ReadAllBytes(strRuta),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Path.GetFileName(strRuta));
});

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
