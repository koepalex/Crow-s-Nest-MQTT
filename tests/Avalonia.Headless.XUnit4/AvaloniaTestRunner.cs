using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

internal sealed class AvaloniaTestRunner : XunitTestRunnerBase<AvaloniaTestRunnerContext, IXunitTest>
{
    public static AvaloniaTestRunner Instance { get; } = new();

    private AvaloniaTestRunner()
    {
    }

    public async ValueTask<RunSummary> Run(
        IXunitTest test,
        IMessageBus messageBus,
        object?[] constructorArguments,
        ExplicitOption explicitOption,
        ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource,
#if XUNIT_V4
        ParallelMode parallelMode,
        ExecutionScheduler scheduler,
#endif
        IReadOnlyCollection<IBeforeAfterTestAttribute> beforeAfterAttributes,
#if XUNIT_V4
        FixtureMappingManager caseFixtureMappings,
#endif
        HeadlessUnitTestSession session)
    {
        await using var ctxt = new AvaloniaTestRunnerContext(
            test,
            messageBus,
            explicitOption,
            aggregator,
            cancellationTokenSource,
#if XUNIT_V4
            parallelMode,
            scheduler,
#endif
            beforeAfterAttributes,
            constructorArguments,
#if XUNIT_V4
            caseFixtureMappings,
#endif
            session
        );
        await ctxt.InitializeAsync();

        return await session.Dispatch(
            async () =>
            {
                var dispatcher = Dispatcher.UIThread;
                var summary = await Run(ctxt);
                dispatcher.RunJobs();
                return summary;
            },
            ctxt.CancellationTokenSource.Token);
    }
}
