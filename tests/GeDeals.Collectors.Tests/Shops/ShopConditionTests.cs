using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>A battery share together with a cycle count above 0 is a used phone (docs/PLAN_0.10.md, section 5.1).</summary>
public class ShopConditionTests
{
    private static ShopCondition Of(string title, ShopRowCondition? shop = null) => ShopConditions.Of(new Dictionary<string, string>(), title, null, null, null, shop, null);

    [Theory]
    [InlineData("iPhone 15 Black 128GB Battery:92% Cycle:339", ShopCondition.Used)]
    [InlineData("Iphone 15 128GB Pink Battery 100% Cycle: 17", ShopCondition.Used)]
    [InlineData("iPhone 17 Pro 256GB Blue Battery:100% Cycles:124", ShopCondition.Used)]
    [InlineData("iPhone 15 128GB ESIM Blue Battery:100% Cycle:0", ShopCondition.New)]
    [InlineData("Power bank 20000mAh, 500 charge cycles", ShopCondition.New)]
    [InlineData("Battery 5000mAh", ShopCondition.New)]
    [InlineData("Battery 100% charged, cycle", ShopCondition.New)]
    [InlineData("აკუმულატორი: YigitAku Battery 12V 6.5AH YTX6.5L-BS(MF) (Motorcycle)", ShopCondition.New)]
    [InlineData("Watch strap, Cycle: 5", ShopCondition.New)]
    public void Battery_and_cycles(string title, ShopCondition expected) => Assert.Equal(expected, Of(title));

    /// <summary>"Cycle: 0" says nothing, so the shop decides. A copy stays a copy.</summary>
    [Fact]
    public void Without_cycles_the_shop_decides()
    {
        Assert.Equal(ShopCondition.Used, Of("iPhone 15 Battery:100% Cycle:0", ShopRowCondition.Used));
        Assert.Equal(ShopCondition.Ad, Of("iPhone 15 Battery:92% Cycle:339", ShopRowCondition.Ad));
        Assert.Equal(ShopCondition.Copy, Of("iPhone 15 (copy) Battery:92% Cycle:339"));
    }
}
