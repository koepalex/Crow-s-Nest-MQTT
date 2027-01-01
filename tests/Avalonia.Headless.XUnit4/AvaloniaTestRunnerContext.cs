using System.Collections.Generic;
using System.Threading;
using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

internal sealed class AvaloniaTestRunnerContext(
    IXunitTest test,
    IMessageBus messageBus,
    ExplicitOption explicitOption,
    ExceptionAggregator aggregator,
    CancellationTokenSource cancellationTokenSource,
#if XUNIT_V4
    ParallelMode parallelMode,
    ExecutionScheduler scheduler,
#endif
    IReadOnlyCollection<IBeforeAfterTestAttribute> beforeAfterTestAttributes,
    object?[] constructorArguments,
#if XUNIT_V4
    FixtureMappingManager caseFixtureMappings,
#endif
    HeadlessUnitTestSession session)
#if XUNIT_V4
    : XunitTestRunnerContext(
        test,
        explicitOption,
        messageBus,
        aggregator,
        cancellationTokenSource,
        parallelMode,
        scheduler,
        beforeAfterTestAttributes,
        constructorArguments,
        caseFixtureMappings)
#else
    : XunitTestRunnerContext(
        test,
        messageBus,
        explicitOption,
        aggregator,
        cancellationTokenSource,
        beforeAfterTestAttributes,
        constructorArguments)
#endif
{
    public HeadlessUnitTestSession Session { get; } = session;
}
