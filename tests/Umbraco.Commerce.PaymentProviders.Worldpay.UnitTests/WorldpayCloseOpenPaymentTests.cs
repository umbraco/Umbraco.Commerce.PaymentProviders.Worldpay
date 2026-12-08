using System.Reflection;
using FluentAssertions;
using Umbraco.Commerce.Common.Logging;
using Umbraco.Commerce.Core.Models;
using Umbraco.Commerce.Core.PaymentProviders;

namespace Umbraco.Commerce.PaymentProviders.Worldpay.UnitTests;

// Story PROV-NOOP AC4: no Worldpay call is known that cancels an unpaid hosted-page payment, and the provider
// holds no transaction id at reset time, so resetting makes no call to Worldpay.
public class WorldpayCloseOpenPaymentTests
{
    [Fact]
    public void Given_The_Worldpay_Provider_Then_It_Declares_Its_Own_CloseOpenPaymentAsync()
    {
        MethodInfo? method = typeof(WorldpayBusinessGateway350PaymentProvider).GetMethod(
            "CloseOpenPaymentAsync",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

        method.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_An_Open_Worldpay_Payment_When_Closing_Then_It_Completes()
    {
        Task task = NewProvider().CloseOpenPaymentAsync(NewContext("123456"));

        await task.ConfigureAwait(true);
        task.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task Given_A_Provider_With_No_Commerce_Context_When_Closing_Then_It_Completes_Without_Needing_One()
    {
        // The provider is built with a null UmbracoCommerceContext and has no HTTP client to call out with.
        Func<Task> act = () => NewProvider().CloseOpenPaymentAsync(NewContext("123456"));

        await act.Should().NotThrowAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Given_An_Empty_Or_Missing_Transaction_Id_When_Closing_Then_It_Does_Not_Throw(string? transactionId)
    {
        Func<Task> act = () => NewProvider().CloseOpenPaymentAsync(NewContext(transactionId));

        await act.Should().NotThrowAsync().ConfigureAwait(true);
    }

    private static WorldpayBusinessGateway350PaymentProvider NewProvider()
        => new(null!, DispatchProxy.Create<ILogger<WorldpayBusinessGateway350PaymentProvider>, NullLoggerProxy>());

    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static T Create<T>(params object?[] args) => (T)Activator.CreateInstance(typeof(T), Flags, null, args, null)!;

    private static void Set(object target, string property, object? value)
        => target.GetType().GetProperty(property, Flags)!.SetValue(target, value);

    // Core's order and context types have internal constructors, so build them by reflection.
    private static PaymentProviderContext<WorldpayBusinessGateway350Settings> NewContext(string? transactionId)
    {
        var state = Create<OrderState>(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), true);
        Set(state, nameof(OrderState.OrderNumber), "ORDER-1");
        Set(state, nameof(OrderState.ShippingMethodId), Guid.NewGuid());
        Set(state, nameof(OrderState.TransactionAmount), ReadOnlyOrderTransactionAmount.ZeroValue(state.CurrencyId));
        Set(state, nameof(OrderState.TransactionId), transactionId);

        var order = Create<OrderReadOnly>(state);
        var urls = Create<PaymentProviderUrlsContext>("https://shop.test/continue", "https://shop.test/cancel", "https://shop.test/error", "https://shop.test/callback");
        var baseCtx = Create<PaymentProviderContext>(order, new Dictionary<string, string>(), urls);

        return Create<PaymentProviderContext<WorldpayBusinessGateway350Settings>>(baseCtx, new WorldpayBusinessGateway350Settings());
    }
}

// Commerce's ILogger<T> is its own interface, so answer every call with a default.
public class NullLoggerProxy : DispatchProxy
{
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        => targetMethod?.ReturnType == typeof(bool) ? true : null;
}
