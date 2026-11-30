using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ConsultasPlan.Data;
using ConsultasPlan.Middleware;
using ConsultasPlan.Options;
using ConsultasPlan.Services;
using ConsultasPlan.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// Sin valor por defecto en appsettings.json: fuera de Development la conexión tiene que
// venir del ambiente, y si falta es preferible no arrancar que crear una base vacía.
var cadenaConexion = builder.Configuration.GetConnectionString("Consultas");
if (string.IsNullOrWhiteSpace(cadenaConexion))
    throw new InvalidOperationException(
        "Falta la cadena de conexión ConnectionStrings:Consultas. En desarrollo se toma de " +
        "appsettings.Development.json o de los user secrets; en otros ambientes, de la variable " +
        "de entorno ConnectionStrings__Consultas.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(cadenaConexion));

builder.Services.AddOptions<ReglasConsultasOptions>()
    .Bind(builder.Configuration.GetSection(ReglasConsultasOptions.Seccion))
    .Validate(o => o.HorasMinimasCancelacion > 0,
        $"{ReglasConsultasOptions.Seccion}:HorasMinimasCancelacion debe estar configurado y ser mayor a 0.")
    .ValidateOnStart();

builder.Services.AddOptions<NegocioOptions>()
    .Bind(builder.Configuration.GetSection(NegocioOptions.Seccion))
    .Validate(o => ExisteZonaHoraria(o.ZonaHoraria),
        $"{NegocioOptions.Seccion}:ZonaHoraria debe estar configurada con un id de zona horaria existente.")
    .ValidateOnStart();

// Las opciones se validan al resolver .Value, antes de buscar la zona: si es inválida,
// el error que se ve es el mensaje de arriba y no una TimeZoneNotFoundException.
builder.Services.AddSingleton<TimeProvider>(sp => new TimeProviderNegocio(
    TimeZoneInfo.FindSystemTimeZoneById(sp.GetRequiredService<IOptions<NegocioOptions>>().Value.ZonaHoraria)));

builder.Services.AddScoped<ICupoService, CupoService>();
builder.Services.AddScoped<IConsultasService, ConsultasService>();
builder.Services.AddScoped<IAfiliadosService, AfiliadosService>();
builder.Services.AddScoped<IProfesionalesService, ProfesionalesService>();
builder.Services.AddScoped<ISedesService, SedesService>();
builder.Services.AddScoped<IEspecialidadesService, EspecialidadesService>();
builder.Services.AddScoped<IPlanesService, PlanesService>();

builder.Services.AddExceptionHandler<ManejadorExcepcionesGlobal>();

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.ReferenceHandler =
        System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    options.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    InicializadorBaseDeDatos.Inicializar(db);
    DbSeeder.Seed(db, scope.ServiceProvider.GetRequiredService<TimeProvider>());
}

// En .NET 8 UseExceptionHandler() sin argumentos no arranca si no se configura un
// pipeline de error o AddProblemDetails, aunque haya un IExceptionHandler registrado.
// Este pipeline vacío nunca se ejecuta: ManejadorExcepcionesGlobal siempre maneja la excepción.
app.UseExceptionHandler(_ => { });

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors();
app.MapControllers();
app.Run();

static bool ExisteZonaHoraria(string? id)
{
    if (string.IsNullOrWhiteSpace(id)) return false;
    try
    {
        TimeZoneInfo.FindSystemTimeZoneById(id);
        return true;
    }
    catch (TimeZoneNotFoundException)
    {
        return false;
    }
}
