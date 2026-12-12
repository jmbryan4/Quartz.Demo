using System.Diagnostics;

namespace Quartz.Demo.Tests;

internal static class WaitUntil
{
    public static async Task<T> Async<T>(Func<Task<T?>> probe, TimeSpan timeout, TimeSpan? poll = null)
        where T : class
    {
        var delay = poll ?? TimeSpan.FromMilliseconds(150);
        var clock = Stopwatch.StartNew();
        T? last = default;
        while (clock.Elapsed < timeout)
        {
            last = await probe();
            if (last is not null)
            {
                return last;
            }

            await Task.Delay(delay);
        }

        throw new TimeoutException($"Condition was not met within {timeout}. Last value: {last}.");
    }

    public static async Task TrueAsync(Func<Task<bool>> probe, TimeSpan timeout, TimeSpan? poll = null)
    {
        var delay = poll ?? TimeSpan.FromMilliseconds(150);
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < timeout)
        {
            if (await probe())
            {
                return;
            }

            await Task.Delay(delay);
        }

        throw new TimeoutException($"Condition was not met within {timeout}.");
    }
}
