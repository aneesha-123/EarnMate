using System.Text;
using Asp.Versioning;
using EarnMate.Api.Error;
using EarnMate.Api.Hubs;
using EarnMate.Api.Notifications;
using EarnMate.Api.Swagger;
using EarnMate.Application.Auth;
using EarnMate.Application.Mapping;
using EarnMate.Application.Notifications;
using EarnMate.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Swashbuckle.AspNetCore.SwaggerGen;
using Azure.Identity;
namespace EarnMate.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            // Connect Azure Key Vault using Managed Identity
            var keyVaultUri = new Uri("https://earnmate-kv-unique.vault.azure.net/");

            builder.Configuration.AddAzureKeyVault(
                keyVaultUri,
                new DefaultAzureCredential()
            );
            var appInsightsConnectionString =
            builder.Configuration["ApplicationInsights:ConnectionString"];

            if (string.IsNullOrWhiteSpace(appInsightsConnectionString))
            {
                throw new InvalidOperationException(
                    "Missing configuration: ApplicationInsights:ConnectionString. Check Azure Key Vault."
                );
            }

            builder.Services.AddApplicationInsightsTelemetry(options =>
            {
                options.ConnectionString = appInsightsConnectionString;
            });

            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(builder.Configuration)
                .WriteTo.Console()
                .WriteTo.File("logs/earnmate-.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            try
            {
                var jwtKey = builder.Configuration["Jwt:Key"]
                ?? throw new InvalidOperationException(
                    "Missing configuration: Jwt:Key. Check Azure Key Vault."
                );
                builder.Host.UseSerilog();

                builder.Services.AddControllers();
                builder.Services.AddSignalR();
                builder
                    .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                    .AddJwtBearer(options =>
                    {
                        options.TokenValidationParameters = new TokenValidationParameters
                        {
                            ValidateIssuer = true,
                            ValidateAudience = true,
                            ValidateLifetime = true,
                            ValidateIssuerSigningKey = true,
                            ValidIssuer = builder.Configuration["Jwt:Issuer"],
                            ValidAudience = builder.Configuration["Jwt:Audience"],
                            IssuerSigningKey = new SymmetricSecurityKey(
                                Encoding.UTF8.GetBytes(jwtKey)
                            ),
                        };

                        // Browser WebSockets cannot set Authorization headers; the JS client
                        // sends the JWT as access_token on the hub URL only. Do not log it.
                        options.Events = new JwtBearerEvents
                        {
                            OnMessageReceived = context =>
                            {
                                var accessToken = context.Request.Query["access_token"];
                                var path = context.HttpContext.Request.Path;
                                if (
                                    !string.IsNullOrEmpty(accessToken)
                                    && path.StartsWithSegments("/hubs/notifications")
                                )
                                {
                                    context.Token = accessToken;
                                }

                                return Task.CompletedTask;
                            },
                        };
                    });
                builder.Services.AddAutoMapper(cfg => { }, typeof(AuthProfile).Assembly);

                // Explicit origins + credentials required for SignalR negotiate / WebSockets
                // from the Vite React app (not AllowAnyOrigin).
                builder.Services.AddCors(options =>
                {
                    options.AddPolicy(
                        "Frontend",
                        policy =>
                            policy
                                .WithOrigins(
                                            "http://localhost:5173",
                                            "http://localhost:5174",
                                            "https://zealous-field-0b48e740f.4.azurestaticapps.net"
                                        )
                                .AllowAnyHeader()
                                .AllowAnyMethod()
                                .AllowCredentials()
                    );
                });
                builder.Services.AddInfrastructure(builder.Configuration);
                builder.Services.AddSingleton<JwtTokenGenerator>();
                builder.Services.AddScoped<
                    INotificationRealtimePublisher,
                    NotificationRealtimePublisher
                >();

                // URL segment versioning: /api/v1/... and /api/v2/...
                // Default remains 1.0 so existing frontend routes stay valid.
                builder
                    .Services.AddApiVersioning(options =>
                    {
                        options.DefaultApiVersion = new ApiVersion(1, 0);
                        options.AssumeDefaultVersionWhenUnspecified = true;
                        options.ReportApiVersions = true;
                        options.ApiVersionReader = new UrlSegmentApiVersionReader();
                    })
                    .AddMvc()
                    .AddApiExplorer(options =>
                    {
                        // Group names become "v1", "v2" for Swagger docs.
                        options.GroupNameFormat = "'v'VVV";
                        options.SubstituteApiVersionInUrl = true;
                    });

                builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
                builder.Services.AddEndpointsApiExplorer();
                builder.Services.AddSwaggerGen(options =>
                {
                    options.AddSecurityDefinition(
                        "Bearer",
                        new OpenApiSecurityScheme
                        {
                            Name = "Authorization",
                            Type = SecuritySchemeType.Http,
                            Scheme = "bearer",
                            BearerFormat = "JWT",
                            In = ParameterLocation.Header,
                            Description = "Paste the login token only. Do not type Bearer.",
                        }
                    );
                    options.AddSecurityRequirement(
                        new OpenApiSecurityRequirement
                        {
                            {
                                new OpenApiSecurityScheme
                                {
                                    Reference = new OpenApiReference
                                    {
                                        Type = ReferenceType.SecurityScheme,
                                        Id = "Bearer",
                                    },
                                },
                                Array.Empty<string>()
                            },
                        }
                    );
                });

                builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
                builder.Services.AddProblemDetails();

                var app = builder.Build();

                app.UseExceptionHandler();
                // Default template uses RequestPath (no query string), so hub access_token is not logged.
                app.UseSerilogRequestLogging();

                if (app.Environment.IsDevelopment())
                {
                    app.UseSwagger();
                    app.UseSwaggerUI(options =>
                    {
                        // Version dropdown: one document per discovered API version.
                        foreach (var description in app.DescribeApiVersions())
                        {
                            options.SwaggerEndpoint(
                                $"/swagger/{description.GroupName}/swagger.json",
                                $"EarnMate {description.GroupName.ToUpperInvariant()}"
                            );
                        }
                    });
                }

                //app.UseHttpsRedirection();
                app.UseCors("Frontend");
                app.UseAuthentication();
                app.UseAuthorization();

                app.MapControllers();
                app.MapHub<NotificationHub>("/hubs/notifications").RequireAuthorization();

                app.Run();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Earnmate Api failed to start");
                throw;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }
    }
}
