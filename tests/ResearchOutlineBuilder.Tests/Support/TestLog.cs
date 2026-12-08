using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace ResearchOutlineBuilder.Tests.Support;

// Everything the app logs while a test runs, so a test can check what was written to the logs.
// Add it to a TestApp with services.AddSingleton<ILoggerProvider>(log).
public sealed class TestLog : ILoggerProvider
{
    public record Entry(string Category, LogLevel Level, string Message, Exception? Exception);

    private readonly ConcurrentQueue<Entry> entries = new();

    public IReadOnlyList<Entry> Entries => [.. entries];

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, entries);

    public void Dispose() { }

    private sealed class Logger(string category, ConcurrentQueue<Entry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            entries.Enqueue(new Entry(category, logLevel, formatter(state, exception), exception));
    }
}
