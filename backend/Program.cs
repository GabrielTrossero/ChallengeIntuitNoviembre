using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Middleware;
using ConsultasPlan.Options;
using ConsultasPlan.Services;
using ConsultasPlan.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=consultas.db"));

builder.Services.AddOptions<ReglasConsultasOptions>()
    .Bind(builder.Configuration.GetSection(ReglasConsultasOptions.Seccion))
    .Validate(o => o.HorasMinimasCancelacion > 0,
        $"{ReglasConsultasOptions.Seccion}:HorasMinimasCancelacion debe estar configurado y ser mayor a 0.")
    .ValidateOnStart();

builder.Services.AddScoped<IConsultasService, ConsultasService>();
builder.Services.AddScoped<IAfiliadosService, AfiliadosService>();
builder.Services.AddScoped<IProfesionalesService, ProfesionalesService>();
builder.Services.AddScoped<ISedesService, SedesService>();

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
    db.Database.EnsureCreated();
    DbSeeder.Seed(db);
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
