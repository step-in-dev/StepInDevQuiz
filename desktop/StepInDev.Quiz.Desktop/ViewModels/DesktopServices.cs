using Microsoft.Extensions.DependencyInjection;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed class DesktopServices
{
    private IServiceProvider? _services;

    public bool IsReady => _services is not null;

    public void Attach(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
    }

    public ServiceGate<TService> For<TService>()
        where TService : notnull =>
        new(this);

    internal IServiceScope CreateScope()
    {
        if (_services is null)
        {
            throw new InvalidOperationException("Приложение не инициализировано.");
        }

        return _services.CreateScope();
    }

    public readonly struct ServiceGate<TService>
        where TService : notnull
    {
        private readonly DesktopServices _owner;

        internal ServiceGate(DesktopServices owner)
        {
            _owner = owner;
        }

        public Task UseAsync(Func<TService, Task> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            return UseAsync(async service =>
            {
                await action(service);
                return 0;
            });
        }

        public async Task<TResult> UseAsync<TResult>(Func<TService, Task<TResult>> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            using var scope = _owner.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<TService>();
            return await action(service);
        }
    }
}
