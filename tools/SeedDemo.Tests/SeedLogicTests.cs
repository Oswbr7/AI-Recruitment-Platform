namespace SeedDemo.Tests;

/// <summary>
/// Lógica pura del walker de transiciones del seed (C7): la cadena del
/// pipeline y los atajos Rejected/Withdrawn.
/// </summary>
public class SeedLogicTests
{
    [Theory]
    [InlineData("Applied", "start-review")]
    [InlineData("Reviewing", "to-interviewing")]
    [InlineData("Interviewing", "offer")]
    public void NextTransitionVerb_ForwardChain(string current, string expected)
    {
        Assert.Equal(expected, SeedLogic.NextTransitionVerb(current, "Offered"));
    }

    [Theory]
    [InlineData("Applied")]
    [InlineData("Reviewing")]
    [InlineData("Interviewing")]
    [InlineData("Offered")]
    public void NextTransitionVerb_Rejected_IsDirectFromAnyNonTerminal(string current)
    {
        Assert.Equal("reject", SeedLogic.NextTransitionVerb(current, "Rejected"));
    }

    [Fact]
    public void NextTransitionVerb_Withdrawn_IsDirect()
    {
        Assert.Equal("withdraw", SeedLogic.NextTransitionVerb("Offered", "Withdrawn"));
    }

    [Fact]
    public void NextTransitionVerb_TerminalState_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SeedLogic.NextTransitionVerb("Rejected", "Applied"));
    }

    [Fact]
    public void PlanTransitions_AppliedToOffered_WalksTheChain()
    {
        var verbs = SeedLogic.PlanTransitions("Applied", "Offered");

        Assert.Equal(new[] { "start-review", "to-interviewing", "offer" }, verbs);
    }

    [Fact]
    public void PlanTransitions_AlreadyAtTarget_IsEmpty()
    {
        Assert.Empty(SeedLogic.PlanTransitions("Applied", "Applied"));
    }

    [Fact]
    public void PlanTransitions_ReviewingToRejected_IsDirect()
    {
        Assert.Equal(new[] { "reject" }, SeedLogic.PlanTransitions("Reviewing", "Rejected"));
    }

    [Fact]
    public void PlanTransitions_AppliedToInterviewing_TwoSteps()
    {
        Assert.Equal(
            new[] { "start-review", "to-interviewing" },
            SeedLogic.PlanTransitions("Applied", "Interviewing"));
    }

    [Fact]
    public void PlanTransitions_OfferedToWithdrawn_IsDirect()
    {
        Assert.Equal(new[] { "withdraw" }, SeedLogic.PlanTransitions("Offered", "Withdrawn"));
    }

    [Fact]
    public void PlanTransitions_FromTerminal_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SeedLogic.PlanTransitions("Withdrawn", "Applied"));
    }
}
