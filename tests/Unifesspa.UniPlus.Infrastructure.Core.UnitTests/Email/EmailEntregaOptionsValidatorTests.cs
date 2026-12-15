namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class EmailEntregaOptionsValidatorTests
{
    [Fact]
    public void Validate_ValoresPadrao_Sucesso()
    {
        EmailEntregaOptions opcoes = new();
        opcoes.PrazoMaximoPendente.Should().Be(TimeSpan.FromHours(2));
        opcoes.RetencaoDoConteudoFalho.Should().Be(TimeSpan.FromDays(7));
        opcoes.RetencaoDoConteudoComAceiteIncerto.Should().Be(TimeSpan.FromDays(3));
        opcoes.GuardaDoRegistroAposAceite.Should().Be(TimeSpan.FromDays(30));
        new EmailEntregaOptionsValidator().Validate(null, opcoes).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validate_PrazosNaoPositivos_RecusaTodos()
    {
        EmailEntregaOptions opcoes = new()
        {
            PrazoMaximoPendente = TimeSpan.Zero,
            RetencaoDoConteudoFalho = TimeSpan.FromTicks(-1),
            RetencaoDoConteudoComAceiteIncerto = TimeSpan.Zero,
            GuardaDoRegistroAposAceite = TimeSpan.Zero
        };
        new EmailEntregaOptionsValidator().Validate(null, opcoes).Failures.Should().HaveCount(4);
    }
}
