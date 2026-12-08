using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using ResearchOutlineBuilder.Models;

namespace ResearchOutlineBuilder.Tests.Support;

// Makes the test database stop answering, the way the hosted database fails when it can't be
// reached even after the app's retries: every query throws RetryLimitExceededException, as
// SQL Server's retry strategy does once it gives up. Add it to a TestApp with AddTo, and set
// Down to true when the database should fail.
public sealed class DatabaseSwitch : DbCommandInterceptor
{
    public bool Down { get; set; }

    public void AddTo(IServiceCollection services) =>
        services.ConfigureDbContext<ResearchOutlineContext>(options => options.AddInterceptors(this));

    private void ThrowIfDown()
    {
        if (Down)
            throw new RetryLimitExceededException("The maximum number of retries was exceeded (test: database down).",
                new TimeoutException("test: the database didn't answer"));
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    { ThrowIfDown(); return result; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    { ThrowIfDown(); return ValueTask.FromResult(result); }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData,
        InterceptionResult<object> result)
    { ThrowIfDown(); return result; }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    { ThrowIfDown(); return ValueTask.FromResult(result); }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData,
        InterceptionResult<int> result)
    { ThrowIfDown(); return result; }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    { ThrowIfDown(); return ValueTask.FromResult(result); }
}
