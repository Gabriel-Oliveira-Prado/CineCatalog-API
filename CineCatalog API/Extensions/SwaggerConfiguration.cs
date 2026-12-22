using Microsoft.OpenApi.Models;

namespace CineCatalog_API.Extensions;

public static class SwaggerConfiguration
{
    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "CineCatalog API",
                Version = "v1",
                Description = "Catálogo, avaliações, playlists e perfis. O login no navegador usa cookies HttpOnly. " +
                    "Clientes com um token de acesso também podem usar o botão Autorizar."
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Informe apenas o token de acesso. O Swagger adiciona o prefixo Bearer."
            });
            options.OperationFilter<SwaggerAuthorizationFilter>();

            // Os comentários dos controladores descrevem as rotas; os da aplicação explicam os dados.
            foreach (var assembly in new[] { typeof(Program).Assembly, typeof(Application.DTOs.MovieResponse).Assembly })
            {
                var path = Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml");
                if (File.Exists(path)) options.IncludeXmlComments(path);
            }
        });
        return services;
    }
}
