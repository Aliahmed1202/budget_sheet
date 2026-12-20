using FluentValidation;
using HammerBudget.Application.Finance;
using Microsoft.Extensions.DependencyInjection;

namespace HammerBudget.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddSingleton<IFinanceEngine, FinanceEngine>();
        return services;
    }
}
