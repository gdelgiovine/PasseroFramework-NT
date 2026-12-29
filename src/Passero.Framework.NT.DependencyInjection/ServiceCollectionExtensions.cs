using Microsoft.Extensions.DependencyInjection;

namespace Passero.Framework.NT.DependencyInjection;

/// <summary>Optional Microsoft DI composition root. The Core is independent of the container.
/// Register an explicit child scope per user/session/edit window, not a global current session.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Context, factory and session are scoped. The factory delegate is invoked once per scope,
    /// can resolve the context and scoped persistence interceptor, and must return a fresh factory
    /// (or a truly stateless non-disposable one). The session borrows the DI-owned factory.</summary>
    public static IServiceCollection AddPasseroSession(this IServiceCollection services,
        Func<IServiceProvider, PasseroSessionContext> contextFactory,
        Func<IServiceProvider, IRepositoryFactory> repositoryFactory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(contextFactory);
        ArgumentNullException.ThrowIfNull(repositoryFactory);
        if (services.Any(d => d.ServiceType == typeof(PasseroSessionContext) ||
            d.ServiceType == typeof(IRepositoryFactory) || d.ServiceType == typeof(PasseroSession)))
            throw new InvalidOperationException("Passero session services are already configured. Configure one factory per scope.");
        services.AddScoped<PasseroSessionContext>(sp => contextFactory(sp) ??
            throw new InvalidOperationException("Session context factory returned null."));
        services.AddScoped<IRepositoryFactory>(sp => repositoryFactory(sp) ??
            throw new InvalidOperationException("Repository factory returned null."));
        services.AddScoped(sp => new PasseroSession(sp.GetRequiredService<PasseroSessionContext>(),
            sp.GetRequiredService<IRepositoryFactory>()));
        return services;
    }

    /// <summary>Optional typed registration for constructor injection; every resolution creates a fresh edit buffer.
    /// No runtime generic activation or assembly scanning. Use an async DI scope for disposal.</summary>
    public static IServiceCollection AddPasseroViewModel<T>(this IServiceCollection services) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(ViewModel<T>)))
            throw new InvalidOperationException("ViewModel already registered.");
        services.AddTransient(sp => sp.GetRequiredService<PasseroSession>().CreateViewModel<T>());
        return services;
    }
    /// <summary>Register a specialized editor with a session-owned repository and explicit constructor factory.</summary>
    public static IServiceCollection AddPasseroViewModel<T, TViewModel>(this IServiceCollection services,
        Func<IServiceProvider, IPasseroRepository<T>, TViewModel> create)
        where T : class, new() where TViewModel : ViewModel<T>
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(create);
        if (services.Any(d => d.ServiceType == typeof(TViewModel)))
            throw new InvalidOperationException("ViewModel already registered.");
        services.AddTransient(sp => sp.GetRequiredService<PasseroSession>()
            .CreateViewModel<T, TViewModel>(repository => create(sp, repository)));
        return services;
    }
}
