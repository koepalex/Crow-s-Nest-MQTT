using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

internal sealed class AvaloniaTestCaseRunner
    : XunitTestCaseRunnerBase<AvaloniaTestCaseRunnerContext, IXunitTestCase, IXunitTest>
{
    public static AvaloniaTestCaseRunner Instance { get; } = new();

    private AvaloniaTestCaseRunner()
    {
    }

    public async ValueTask<RunSummary> Run(
        IXunitTestCase testCase,
        IReadOnlyCollection<IXunitTest> tests,
        IMessageBus messageBus,
        ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource,
#if XUNIT_V4
        ParallelMode parallelMode,
        ExecutionScheduler scheduler,
#endif
        string displayName,
        string? skipReason,
        ExplicitOption explicitOption,
#if XUNIT_V4
        object?[] constructorArguments,
        FixtureMappingManager methodFixtureMappings)
#else
        object?[] constructorArguments)
#endif
    {
        var session = HeadlessUnitTestSession.GetOrStartForAssembly(testCase.TestClass.Class.Assembly);

        await using var ctxt = new AvaloniaTestCaseRunnerContext(
            testCase,
            tests,
            messageBus,
            aggregator,
            cancellationTokenSource,
#if XUNIT_V4
            parallelMode,
            scheduler,
#endif
            displayName,
            skipReason,
            explicitOption,
            constructorArguments,
#if XUNIT_V4
            methodFixtureMappings,
#endif
            session);
        await ctxt.InitializeAsync();

        return await Run(ctxt);
    }

    protected override ValueTask<RunSummary> RunTest(
        AvaloniaTestCaseRunnerContext ctxt,
        IXunitTest test)
        => AvaloniaTestRunner.Instance.Run(
            test,
            ctxt.MessageBus,
            ctxt.ConstructorArguments,
            ctxt.ExplicitOption,
            ctxt.Aggregator.Clone(),
            ctxt.CancellationTokenSource,
#if XUNIT_V4
            ctxt.ParallelMode,
            ctxt.Scheduler,
#endif
            ctxt.BeforeAfterTestAttributes,
#if XUNIT_V4
            ctxt.CaseFixtureMappings,
#endif
            ctxt.Session);
}
