namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;

/// <summary>O solicitante do pedido sempre traz o e-mail verificado da sessão; sem ele, não existe solicitante.</summary>
public sealed class SolicitanteDoPedidoTests
{
    [Fact(DisplayName = "O solicitante guarda o e-mail verificado da sessão, em minúsculas")]
    public void De_ComEmailVerificado_GuardaOEmailNormalizado()
    {
        SolicitanteDoPedido solicitante = SolicitanteDoPedido.De(Betina with { Email = "Betina-DasNeves81@uniplus-test.local" });

        solicitante.Email.Should().Be("betina-dasneves81@uniplus-test.local");
        solicitante.Identidade.Should().Be(Betina.Identidade);
    }

    [Theory(DisplayName = "Sessão sem e-mail verificado não monta solicitante")]
    [InlineData(null, true)]
    [InlineData("  ", true)]
    [InlineData("betina-dasneves81@uniplus-test.local", false)]
    public void De_SemEmailVerificado_NaoMonta(string? email, bool verificado)
    {
        Action montar = () => SolicitanteDoPedido.De(Betina with { Email = email, EmailVerificado = verificado });

        montar.Should().Throw<InvalidOperationException>();
    }
}
