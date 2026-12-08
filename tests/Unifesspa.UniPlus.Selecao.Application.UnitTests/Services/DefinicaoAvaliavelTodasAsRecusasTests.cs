namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaDefinicaoDasRegrasDeDerivacao;

public sealed class DefinicaoAvaliavelTodasAsRecusasTests
{
    [Fact]
    public void DaConfiguracaoViva_DoisDadosNaoColetaveis_RetornaAmbasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        processo.DefinirItens([
            DadoColetadoDeTeste.Coletando("DADO_A", 0).DoTipo(TipoDeCampo.SimOuNao).Construir(),
            DadoColetadoDeTeste.Coletando("DADO_B", 1).DoTipo(TipoDeCampo.SimOuNao).Construir(),
        ]).IsSuccess.Should().BeTrue();

        Result<DefinicaoAvaliavel> resultado = DefinicaoAvaliavelDoProcesso.DaConfiguracaoViva(processo, CatalogoDoConjuntoBasico.Dados);

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(
            "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado", "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado");
    }

    [Fact]
    public void DaConfiguracaoViva_DerivacoesForaDoDominio_RetornaTodasSemCampo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        processo.DefinirRegrasDerivacao([Derivacao("B_", "FORA"), Derivacao("A_", "FORA", "OUTRO")]).IsSuccess.Should().BeTrue();
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoDoConjuntoBasico.Com([Dado("A_"), Dado("B_")]);
        Result<DefinicaoAvaliavel> resultado = DefinicaoAvaliavelDoProcesso.DaConfiguracaoViva(processo, catalogo);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, "RegrasDerivacaoDado.ContribuiForaDoDominio"),
            (null, "RegrasDerivacaoDado.ContribuiForaDoDominio"),
            (null, "RegrasDerivacaoDado.ContribuiForaDoDominio"));
        resultado.Errors.Select(static e => e.Error.Message).Should().SatisfyRespectively(
            e => e.Should().Contain("A_"), e => e.Should().Contain("A_"), e => e.Should().Contain("B_"));
    }

    [Fact]
    public void DaConfiguracaoViva_DoisPressupostosSemCadastro_RetornaAmbosNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).DoTipo(TipoDeCampo.SimOuNao)
            .ExibidoQuando(ExibicaoDeTeste.QuandoTodas([("FAIXA_ETARIA", Operador.Igual, true), ("IDADE_NA_DATA_DO_ENVIO", Operador.Igual, true)]))
            .Construir()]).IsSuccess.Should().BeTrue();
        Result<DefinicaoAvaliavel> resultado = DefinicaoAvaliavelDoProcesso.DaConfiguracaoViva(processo, [.. CatalogoDoConjuntoBasico.Com([VocabularioSeed().Single(static d => d.Codigo == "BAIXA_RENDA")])
            .Where(static d => d.Codigo is not "FAIXA_ETARIA" and not "IDADE_NA_DATA_DO_ENVIO")]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, "ProcessoSeletivo.PressupostoSemCadastro"), (null, "ProcessoSeletivo.PressupostoSemCadastro"));
        resultado.Errors.Select(static e => e.Error.Message).Should().SatisfyRespectively(
            e => e.Should().Contain("FAIXA_ETARIA"), e => e.Should().Contain("IDADE_NA_DATA_DO_ENVIO"));
    }

    private static ConfiguracaoDerivacaoDado Derivacao(string codigo, params string[] contribuicoes) =>
        ConfiguracaoDerivacaoDado.Criar(codigo, [.. contribuicoes.Select((valor, i) =>
            RegraDerivacaoConfigurada.Criar(i, valor, []).Value!)]).Value!;

    private static DadoCandidatoView Dado(string codigo) => DadoDerivadoDoCatalogo(codigo, codigo, TipoDoDado.Opcao,
        QuantidadeDeValores.ValorUnico, ["VALIDO"], [new DadoValorDominioViewItem("VALIDO", "Válido", 0, true)], FonteValoresDado.Catalogo);
}
