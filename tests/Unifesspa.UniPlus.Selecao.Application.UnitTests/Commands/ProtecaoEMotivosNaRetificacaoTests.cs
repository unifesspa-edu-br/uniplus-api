namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

/// <summary>
/// A retificação recusa o que voltou a pendente na proteção de dados depois de vinculado (UNI-REQ-0144) e confere
/// a configuração antes das recusas da operação.
/// </summary>
public sealed class ProtecaoEMotivosNaRetificacaoTests
{
    [Fact(DisplayName = "Retificar recusa o tipo da exigência que voltou a pendente na proteção de dados")]
    public async Task Retificar_TipoPendente_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComTipoDaExigenciaPendente();

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.TipoDocumentoComProtecaoPendente");
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar recusa o dado citado que voltou a pendente na proteção de dados")]
    public async Task Retificar_DadoPendente_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        await cenario.ComDadoCitadoPendenteAsync();

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.DadoComProtecaoPendente");
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar recusa a proteção pendente do tipo da exigência antes do eixo alterado do dado, porque a configuração se confere antes da operação")]
    public async Task Retificar_RecusaDaConfiguracao_PrecedeAsRecusasDaOperacao()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { DominioCongelado = TipoDoDado.Opcao });
        cenario.ComTipoDaExigenciaPendente();

        (Result resposta, IEnumerable<object> _) = await cenario.RetificarAsync();

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal(
            "ProcessoSeletivo.TipoDocumentoComProtecaoPendente", CodigoDaRecusaDoEixoAlterado);
    }
}
