namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRegraDeHomologacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class ModalidadeNaRegraDeHomologacaoTests
{
    [Fact]
    public async Task DefinirFases_ModalidadeNaoOfertada_RecusaComNome()
    {
        CenarioDaAplicacaoDoModeloDeFormulario modelo = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.Para(modelo.Processo)
            .ComTipoDeAto(TipoAtoDaClassificacao()).ComDadosNoCatalogo([.. modelo.Catalogo]);
        cenario.Modalidades.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([
            new ModalidadeView(Guid.NewGuid(), "AC_PCD", "Nome da modalidade", null, "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, null, null, null, null, PredicadoDnf.SemClausula, null, null),
        ]);
        CondicaoDeHomologacaoInput condicao = Condicao(enquadramento: [[new("MODALIDADE", "IGUAL", JsonSerializer.SerializeToElement("AC_PCD"))]]);
        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(alternativas: [Alternativa(condicao)])));
        resultado.Errors.Should().Contain(e => e.Error.Code == "PredicadoDnf.ValorForaDoDominio" && e.Error.Message.Contains("AC_PCD — Nome da modalidade", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DefinirFases_OpcaoNaoOfertada_RecusaSemExporValor()
    {
        CenarioDaAplicacaoDoModeloDeFormulario modelo = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        modelo.DeclararAtendimentoEspecializado();
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.Para(modelo.Processo)
            .ComTipoDeAto(TipoAtoDaClassificacao()).ComDadosNoCatalogo([.. modelo.Catalogo]);
        CondicaoDeHomologacaoInput condicao = Condicao(enquadramento: [[new("CONDICAO_ATENDIMENTO", "IGUAL", JsonSerializer.SerializeToElement("NAO_OFERTADA"))]]);
        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(alternativas: [Alternativa(condicao)])));
        resultado.Errors.Should().Contain(e => e.Error.Code == "PredicadoDnf.ValorForaDoDominio" && e.Error.Message ==
            "O valor informado não está entre os valores permitidos para o dado.");
    }
}
