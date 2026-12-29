using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Options;

namespace PersonalWeb.Data.Repositories;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Supabase client (service-role key) and repositories for all content models.
    /// The host must configure <see cref="SupabaseOptions"/>.
    /// </summary>
    public static IServiceCollection AddSupabaseData(this IServiceCollection services)
    {
        services.TryAddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<SupabaseOptions>>().Value;
            var clientOptions = new Supabase.SupabaseOptions
            {
                AutoRefreshToken = false,
                AutoConnectRealtime = false,
                Schema = string.IsNullOrWhiteSpace(options.Schema) ? SupabaseOptions.DefaultSchema : options.Schema,
            };
            return new Supabase.Client(options.Url, options.ServiceRoleKey, clientOptions);
        });

        AddContent<Announcement>(services);
        AddContent<Blog>(services);
        AddContent<Certification>(services);
        AddContent<Contact>(services);
        AddContent<Education>(services);
        AddContent<Experience>(services);
        AddContent<Research>(services);

        return services;
    }

    private static void AddContent<T>(IServiceCollection services) where T : ContentModel, new()
    {
        services.TryAddSingleton<SupabaseContentRepository<T>>();
        services.TryAddSingleton<IContentRepository<T>>(sp => sp.GetRequiredService<SupabaseContentRepository<T>>());
        services.TryAddSingleton<IContentUpserter<T>>(sp => sp.GetRequiredService<SupabaseContentRepository<T>>());
    }
}
