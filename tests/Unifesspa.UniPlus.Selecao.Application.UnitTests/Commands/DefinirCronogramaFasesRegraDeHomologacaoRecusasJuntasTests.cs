namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRegraDeHomologacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>
/// A regra de homologação das inscrições quando recusada junto de outras recusas da mesma edição do cronograma: o resultado
/// apontado, os produtos, a regra de recurso e as demais fases acumulam, cada recusa no campo que a causou (ADR-0125).
/// </summary>
public sealed class DefinirCronogramaFasesRegraDeHomologacaoRecusasJuntasTests
{
    private static FaseCronogramaInput FaseComRecursoRecusado(CenarioDoCronogramaDeFases cenario, RegraDeHomologacaoInput regra) =>
        Fase(cenario, regra) with
        {
            Produtos = [ProdutoDaClassificacao("PRELIMINAR")],
            RegraRecurso = RecursoAncoradoNaClassificacao() with { RegraCodigo = RegraDoFadaDeTeste().Codigo },
        };

    [Fact(DisplayName = "Resultado apontado que não é produto da fase é recusado no campo do resultado")]
    public async Task Handle_ResultadoQueNaoEProdutoDaFase_RecusaNoResultado()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra("OUTRO_RESULTADO", Alternativa(Condicao()))));

        Recusas(resultado).Should().Equal(($"{CampoDaRegra}.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado));
        cenario.Processo.CronogramaFases.Should().BeEmpty();
    }

    [Fact(DisplayName = "Regra sem resultado apontado é recusada como resultado não declarado")]
    public async Task Handle_RegraSemResultado_RecusaNoResultado()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(resultado: null, Alternativa(Condicao()))));

        Recusas(resultado).Should().Equal(($"{CampoDaRegra}.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado));
    }

    [Fact(DisplayName = "A recusa da condição acumula com a do resultado apontado que não é produto da fase")]
    public async Task Handle_CondicaoRecusadaEResultadoForaDaFase_AcumulaAsDuas()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra("OUTRO_RESULTADO", Alternativa(Condicao(edicao: 1997)))));

        Recusas(resultado).Should().Equal(
            ($"{CampoDaRegra}.alternativas[0].condicoes[0].edicaoDoExame", HomologacaoDasInscricoesErrorCodes.EdicaoDoExameInvalida),
            ($"{CampoDaRegra}.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado));
    }

    [Fact(DisplayName = "A recusa da condição acumula com a falta do resultado da regra")]
    public async Task Handle_CondicaoRecusadaESemResultado_AcumulaAsDuas()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(resultado: null, Alternativa(Condicao(tipo: "TAXA_PAGA")))));

        Recusas(resultado).Should().Equal(
            ($"{CampoDaRegra}.alternativas[0].condicoes[0].tipo", HomologacaoDasInscricoesErrorCodes.CondicaoNaoDisponivel),
            ($"{CampoDaRegra}.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado));
    }

    private static FaseCronogramaInput FaseComProdutoDePapelDesconhecido(CenarioDoCronogramaDeFases cenario, RegraDeHomologacaoInput regra) =>
        Fase(cenario, regra) with { Produtos = [new ProdutoDaFaseInput(AtoDaClassificacao, "PAPEL_QUE_NAO_EXISTE")] };

    [Fact(DisplayName = "O produto recusado não esconde a falta do resultado da regra: a falta não depende dos produtos")]
    public async Task Handle_ProdutoRecusadoESemResultado_AcumulaAsDuas()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(FaseComProdutoDePapelDesconhecido(cenario, Regra(resultado: null)));

        Recusas(resultado).Should().Equal(
            ("fases[0].produtos[0].papel", "ProdutoDaFase.PapelDesconhecido"),
            ($"{CampoDaRegra}.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado));
    }

    [Fact(DisplayName = "O produto recusado deixa sem julgar o resultado apontado, que pode ser justamente ele")]
    public async Task Handle_ProdutoRecusadoEResultadoApontado_NaoJulgaOResultado()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(FaseComProdutoDePapelDesconhecido(cenario, Regra("PRODUTO_QUE_NAO_EXISTE")));

        Recusas(resultado).Select(static r => r.Campo).Should().Equal("fases[0].produtos[0].papel");
    }

    [Fact(DisplayName = "O produto recusado acumula com a recusa da condição, antes da falta do resultado")]
    public async Task Handle_ProdutoCondicaoEResultado_AcumulaNaOrdemDaDeclaracao()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(
            FaseComProdutoDePapelDesconhecido(cenario, Regra(resultado: null, Alternativa(Condicao(edicao: 1997)))));

        Recusas(resultado).Select(static r => r.Campo).Should().Equal(
            "fases[0].produtos[0].papel",
            $"{CampoDaRegra}.alternativas[0].condicoes[0].edicaoDoExame",
            $"{CampoDaRegra}.resultadoAtoCodigo");
    }

    [Fact(DisplayName = "Todos os erros dos parâmetros do recurso acumulam com a falta do resultado da homologação")]
    public async Task Handle_ParametrosDoRecursoRecusados_AcumulaTodosComAHomologacao()
    {
        CenarioDoCronogramaDeFases cenario = Cenario().ComRegraNoCatalogo(RegraDePrazoDeRecurso());
        RegraRecursoFaseInput recurso = RecursoAncoradoNaClassificacao() with
        {
            PrazoValor = 0m,
            EfeitoSuspensivo = null,
            QuemPodeRecorrer = null,
        };
        Result resultado = await cenario.DefinirFasesAsync(
            Fase(cenario, Regra(resultado: null)) with { Produtos = [ProdutoDaClassificacao("PRELIMINAR")], RegraRecurso = recurso });

        Recusas(resultado).Should().Equal(RecusasDoRecursoComAHomologacao);
    }

    private static readonly (string? Campo, string Codigo)[] RecusasDoRecursoComAHomologacao =
    [
        ("fases[0].regraRecurso.prazoValor", "RegraRecursoFase.PrazoNaoPositivo"),
        ("fases[0].regraRecurso.efeitoSuspensivo", "RegraRecursoFase.EfeitoSuspensivoNaoDeclarado"),
        ("fases[0].regraRecurso.quemPodeRecorrer", "RegraRecursoFase.QuemPodeRecorrerNaoDeclarado"),
        ($"{CampoDaRegra}.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado),
    ];

    [Fact(DisplayName = "A regra de recurso recusada não impede a conferência da regra de homologação da mesma fase")]
    public async Task Handle_RegraDeRecursoRecusada_AcumulaComARegraDeHomologacao()
    {
        CenarioDoCronogramaDeFases cenario = Cenario().ComRegraNoCatalogo(RegraDoFadaDeTeste());

        Result resultado = await cenario.DefinirFasesAsync(
            FaseComRecursoRecusado(cenario, Regra(AtoDaClassificacao, Alternativa(Condicao(edicao: 1997)))));

        Recusas(resultado).Should().Equal(
            ("fases[0].regraRecurso.regraCodigo", "RegraRecursoFase.RegraCatalogoInvalida"),
            ($"{CampoDaRegra}.alternativas[0].condicoes[0].edicaoDoExame", HomologacaoDasInscricoesErrorCodes.EdicaoDoExameInvalida));
        resultado.Errors[0].Error.Message.Should().NotContain(RegraDoFadaDeTeste().Codigo).And.NotContain(RegraDoFadaDeTeste().Versao);
    }

    [Fact(DisplayName = "A regra de recurso recusada em uma fase não impede a conferência das demais fases")]
    public async Task Handle_RegraDeRecursoRecusada_AcumulaComAsDemaisFases()
    {
        CenarioDoCronogramaDeFases cenario = Cenario().ComRegraNoCatalogo(RegraDoFadaDeTeste());
        FaseCronogramaInput outraFase = cenario.CadastrarFase(FaseCanonicaRecorrivel()) with { Ordem = 2, RegraDeHomologacao = Regra("OUTRO_RESULTADO") };

        Result resultado = await cenario.DefinirFasesAsync(FaseComRecursoRecusado(cenario, Regra()), outraFase);

        Recusas(resultado).Should().Equal(
            ("fases[0].regraRecurso.regraCodigo", "RegraRecursoFase.RegraCatalogoInvalida"),
            ("fases[1].regraDeHomologacao.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado));
    }

    [Fact(DisplayName = "A recusa da regra acumula com a da janela invertida da mesma fase e com a da regra de outra fase")]
    public async Task Handle_RegraRecusadaEOutrasRecusas_AcumulaPorFase()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();
        FaseCronogramaInput comJanelaInvertida = Fase(cenario, Regra(AtoDaClassificacao, Alternativa(Condicao(edicao: 1997)))) with
        {
            Inicio = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
            Fim = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        };
        FaseCronogramaInput outraFase = cenario.CadastrarFase(FaseCanonicaRecorrivel()) with { Ordem = 2, RegraDeHomologacao = Regra("OUTRO_RESULTADO") };

        Result resultado = await cenario.DefinirFasesAsync(comJanelaInvertida, outraFase);

        Recusas(resultado).Should().Equal(
            ($"{CampoDaRegra}.alternativas[0].condicoes[0].edicaoDoExame", HomologacaoDasInscricoesErrorCodes.EdicaoDoExameInvalida),
            ("fases[0].fim", "FaseCronograma.JanelaInvertida"),
            ("fases[1].regraDeHomologacao.resultadoAtoCodigo", HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado));
    }

    [Fact(DisplayName = "A recusa da regra não muda o processo nem grava")]
    public async Task Handle_RegraRecusada_NaoMutaOProcessoNemGrava()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(AtoDaClassificacao, Alternativa(Condicao(tipo: null)))));

        resultado.IsFailure.Should().BeTrue();
        cenario.Processo.CronogramaFases.Should().BeEmpty();
        await cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
