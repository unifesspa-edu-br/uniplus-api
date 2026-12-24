namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FormaEmVigorTests
{
    [Fact(DisplayName = "Sem definição da unidade, vale a forma manual na revisão zero")]
    public void SemDefinicao_ValeManual()
    {
        FormaEmVigor.SemDefinicao.Should().Be(new FormaEmVigor(FormaDeEncaminhamento.Manual, 0));
        FormaEmVigor.SemDefinicao.Definida.Should().BeFalse();
    }

    [Theory(DisplayName = "A primeira definição muda o registro, mesmo quando repete a forma que já valia")]
    [InlineData(FormaDeEncaminhamento.Manual)]
    [InlineData(FormaDeEncaminhamento.Automatica)]
    public void PrimeiraDefinicao_SempreMuda(FormaDeEncaminhamento forma) =>
        FormaEmVigor.SemDefinicao.MudaPara(forma).Should().BeTrue();

    [Theory(DisplayName = "Depois de definida, só a forma diferente muda o registro")]
    [InlineData(FormaDeEncaminhamento.Automatica, false)]
    [InlineData(FormaDeEncaminhamento.Manual, true)]
    public void FormaDefinida_SoMudaParaOutra(FormaDeEncaminhamento forma, bool muda) =>
        new FormaEmVigor(FormaDeEncaminhamento.Automatica, 1).MudaPara(forma).Should().Be(muda);

    [Fact(DisplayName = "A revisão que a unidade leu e ainda vale é aceita")]
    public void ConferirRevisao_Igual_Aceita() =>
        new FormaEmVigor(FormaDeEncaminhamento.Automatica, 2).ConferirRevisao(2).IsSuccess.Should().BeTrue();

    [Theory(DisplayName = "A revisão que já não vale é recusada, com a forma em vigor na mensagem")]
    [InlineData(1)]
    [InlineData(3)]
    public void ConferirRevisao_Diferente_Recusa(int lida)
    {
        Result conferencia = new FormaEmVigor(FormaDeEncaminhamento.Automatica, 2).ConferirRevisao(lida);

        conferencia.Error!.Code.Should().Be(FormaDeEncaminhamentoErrorCodes.Desatualizada);
        conferencia.Error.Message.Should().Be("O modo de distribuição das pessoas em vigor agora é «Automático». Recarregue a página antes de mudar.");
    }

    [Theory(DisplayName = "A forma tem o código do contrato e o nome que a pessoa lê")]
    [InlineData(FormaDeEncaminhamento.Automatica, "AUTOMATICA", "Automático")]
    [InlineData(FormaDeEncaminhamento.Manual, "MANUAL", "Manual")]
    public void Forma_CodigoERotulo(FormaDeEncaminhamento forma, string codigo, string rotulo)
    {
        forma.Codigo().Should().Be(codigo);
        forma.Rotulo().Should().Be(rotulo);
    }
}
