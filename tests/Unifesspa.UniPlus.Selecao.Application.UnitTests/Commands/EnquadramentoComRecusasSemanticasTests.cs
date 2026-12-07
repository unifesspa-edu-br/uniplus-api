namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRegraDeHomologacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class EnquadramentoComRecusasSemanticasTests
{
    [Fact]
    public async Task DefinirFases_DuasCondicoesDesconhecidas_ApresentaAsDuasPosicoes()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        CondicaoDeHomologacaoInput condicao = Condicao(enquadramento:
            [[new("DADO_DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement("A"))],
             [new("OUTRO_DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement("B"))]]);
        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(alternativas: [Alternativa(condicao)])));
        const string campo = "fases[0].regraDeHomologacao.alternativas[0].condicoes[0].enquadramento";
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Message)).Should().Equal(
            ($"{campo}[0][0].dado", "O dado informado não está cadastrado."),
            ($"{campo}[1][0].dado", "O dado informado não está cadastrado."));
    }
}
