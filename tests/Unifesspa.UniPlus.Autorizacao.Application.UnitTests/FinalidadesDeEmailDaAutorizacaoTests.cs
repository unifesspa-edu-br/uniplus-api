namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.Avisos;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Instalacoes;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;

public sealed class FinalidadesDeEmailDaAutorizacaoTests
{
    [Fact]
    public void Finalidades_DefinicoesDosEmissores_ContemTodasSemBrancosOuRepeticoes()
    {
        IReadOnlyCollection<string> finalidades = new FinalidadesDeEmailDaAutorizacao().Finalidades;
        finalidades.Should().BeEquivalentTo(FinalidadesEsperadas());
        finalidades.Should().OnlyContain(finalidade => !string.IsNullOrWhiteSpace(finalidade));
        finalidades.Should().OnlyHaveUniqueItems();
    }

    private static IEnumerable<string> FinalidadesEsperadas()
    {
        SituacaoDoPedido[] situacoes =
        [
            SituacaoDoPedido.AguardandoBeneficiario, SituacaoDoPedido.AguardandoGestor,
            SituacaoDoPedido.AguardandoProtecaoDeDados, SituacaoDoPedido.Aprovado,
            SituacaoDoPedido.Recusado, SituacaoDoPedido.Cancelado,
        ];
        return Enum.GetValues<TipoDeAviso>().Select(tipo => tipo.Finalidade())
            .Concat(situacoes.Select(situacao => TextosDoAvisoDoPedido.Da(situacao).Finalidade))
            .Append(TextosDoAvisoDoPedido.AceiteDoProprioTermo.Finalidade)
            .Append(MensagemDoCodigoDeConfirmacao.Finalidade);

    }
}
