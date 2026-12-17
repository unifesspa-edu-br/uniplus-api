namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;
using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDaApuracaoDaHomologacao
{
    private readonly CenarioDosProdutosPrevistos _produtos = new();
    internal ProdutoDaFase Preliminar { get; } = CenarioDosProdutosPrevistos.Par().Preliminar;
    internal ProdutoDaFase Definitivo { get; } = CenarioDosProdutosPrevistos.Par().Definitivo;
    internal FaseCronograma Fase { get; private set; } = null!;
    internal EtapaProcesso? Etapa { get; private set; }
    internal int NumeroDaVersao { get; private set; }

    internal async Task PrepararAsync(RegraDeHomologacaoDasInscricoes? regra, IReadOnlyList<ProdutoDaFase> produtos, bool comEtapa = false)
    {
        Fase = CriarFase(regra, produtos);
        Etapa = comEtapa ? CriarEtapaDoEnem() : null;
        _produtos.Cronograma([Fase], Etapa is null ? [] : [Etapa]);
        VersaoConfiguracao versao = (await _produtos.Processos.ObterVersaoVigenteAsync(_produtos.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;
        NumeroDaVersao = versao.NumeroVersao;
        _produtos.Processos.ObterVersaoPorNumeroAsync(_produtos.ProcessoId, NumeroDaVersao, Arg.Any<CancellationToken>()).Returns(versao);
        _produtos.Processos.ObterVersoesAsync(_produtos.ProcessoId, Arg.Any<CancellationToken>()).Returns([versao]);
    }

    internal static RegraDeHomologacaoDasInscricoes Regra(params AlternativaDeCondicoes[] alternativas) =>
        RegraDeHomologacaoDasInscricoes.Declarar(CenarioDosProdutosPrevistos.Materia, alternativas);

    internal static AlternativaDeCondicoes Alternativa(params CondicaoDeHomologacao[] condicoes) =>
        AlternativaDeCondicoes.Declarar(condicoes).Value!;

    internal static CondicaoDeHomologacao Condicao(int edicao, bool comEnquadramento = false)
    {
        PredicadoDnf? enquadramento = comEnquadramento ? PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement("AMPLA")).Value!)]).Value! : null;
        Result<CondicaoDeHomologacao> resultado = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", edicao, null, enquadramento);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }

    internal OcorrenciaDaHomologacao Ocorrencia(FaseCronograma fase, ProdutoDaFase produto, int ciclo = 1) =>
        OcorrenciaDaHomologacao.Criar(_produtos.ProcessoId, IdentidadeDoItemDoEdital.DaFase(fase, produto).Chave, ciclo);

    internal async Task<Result<HomologacaoResolvida>> ResolverAsync(OcorrenciaDaHomologacao ocorrencia, int? numeroDaVersao = null) =>
        await new ResolvedorDaOcorrenciaDaHomologacao(new(_produtos.Processos, _produtos.Codecs),
            new(_produtos.Atos, new(_produtos.Processos, _produtos.Codecs)))
            .ResolverAsync(ocorrencia, numeroDaVersao ?? NumeroDaVersao, CancellationToken.None);

    internal async Task<HomologacaoResolvida> HomologacaoAsync() =>
        new(Ocorrencia(Fase, Preliminar), await _produtos.VigenteAsync(), Fase, 0);

    internal static FaseCronograma CriarFase(RegraDeHomologacaoDasInscricoes? regra, IReadOnlyList<ProdutoDaFase> produtos)
    {
        Result<FaseCronograma> resultado = FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HOMOLOGACAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: CenarioDosProdutosPrevistos.Agora, Fim: CenarioDosProdutosPrevistos.Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(produtos, RegraRecurso: null, RegraDeHomologacao: regra), []);
        resultado.IsSuccess.Should().BeTrue($"a fase deve ser válida: {resultado.Error}");
        return resultado.Value!;
    }

    private static EtapaProcesso CriarEtapaDoEnem() => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa("ENEM", CaraterEtapa.Classificatoria,
            TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "ENEM", "ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, 1, null),
        new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;
}
