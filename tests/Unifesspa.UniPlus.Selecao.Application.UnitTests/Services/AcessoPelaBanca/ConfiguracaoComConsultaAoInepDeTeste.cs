namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A configuração publicada de teste com fases que homologam as inscrições confirmando o INEP, e as etapas que o
/// cenário pede: o que a banca da consulta ao INEP lê.
/// </summary>
internal static class ConfiguracaoComConsultaAoInepDeTeste
{
    internal static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value!;

    /// <summary>A fase que publica o resultado da homologação com a confirmação do INEP da edição, com as bancas e o produto dados.</summary>
    internal static FaseCronograma FaseQueConfirmaOInep(
        string codigo, int ordem, int edicao, BancaRequerida[] bancas, ProdutoDaFase? produto = null, UnidadeResponsavelSnapshot? unidade = null, bool semUnidade = false) =>
        FaseCronograma.Criar(
            Chave($"fase_{ordem}"),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: null, Fim: null, UnidadeResponsavel: semUnidade ? null : unidade ?? UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(
                [produto ?? ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo)], edicaoDoExame: edicao, comConfirmacaoDoInep: true),
            bancas).Value!;

    internal static FaseCronograma FaseSemHomologacao(string codigo, BancaRequerida banca) =>
        FaseCronograma.Criar(Chave("fase_nota"),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), [banca]).Value!;

    /// <summary>A fase que homologa as inscrições e admite recurso da homologação, com as bancas e a unidade dadas.</summary>
    internal static FaseCronograma FaseComRecurso(IReadOnlyList<BancaRequerida> bancas, UnidadeResponsavelSnapshot? unidade) =>
        FaseCronograma.Criar(
            Chave("fase_recurso"),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HOMOLOGACAO_DAS_INSCRICOES", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: unidade),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(),
            bancas).Value!;

    internal static BancaRequerida BancaDeImportacao(string chave) =>
        BancaRequerida.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), [], BancasDeTeste.Regra());

    internal static BancaDaEtapa BancaDeImportacaoNaEtapa(string chave) =>
        BancaDaEtapa.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra());

    internal static BancaRequerida BancaDeHomologacao(string chave) =>
        BancaRequerida.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), [], BancasDeTeste.Regra());

    internal static BancaDaEtapa BancaDeHomologacaoNaEtapa(string chave) =>
        BancaDaEtapa.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), BancasDeTeste.Regra());

    /// <summary>Um produto que a banca de chave dada publica, indicada como responsável.</summary>
    internal static ProdutoDaFase ProdutoIndicando(string chaveDaBanca) =>
        ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo, chaveDaBanca);

    /// <summary>A etapa com a nota do ENEM; com a fase dada, acontece nela e leva as bancas dadas.</summary>
    internal static EtapaProcesso EtapaDaNota(string? faseCodigo = null, params BancaDaEtapa[] bancas) => Etapa("nota_enem", "NOTA_ENEM", notaDeOrigemNoEnem: true, faseCodigo, bancas);

    internal static EtapaProcesso Etapa(string chave, string tipo, bool notaDeOrigemNoEnem, string? faseCodigo, BancaDaEtapa[] bancas)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Chave(chave),
            new IdentificacaoDaEtapa(Nome: tipo, Carater: CaraterEtapa.Classificatoria,
                TipoEtapa: TipoEtapaSnapshot.Criar(CadastrosVivos.IdentidadeDe(tipo), tipo, tipo, admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: notaDeOrigemNoEnem, exigeCorrecaoIndependente: false).Value!,
                Ordem: 1, FaseCodigo: faseCodigo),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: notaDeOrigemNoEnem ? null : FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirBancas(bancas);
        return etapa;
    }

    /// <summary>A configuração com as fases e as etapas dadas, e o restante do processo de teste.</summary>
    internal static ConfiguracaoPublicada Configuracao(FaseCronograma[] fases, params EtapaProcesso[] etapas)
    {
        ConfiguracaoPublicada modelo = DivulgacaoDeTeste.ConfiguracaoDe(ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU"));
        return new ConfiguracaoPublicada(
            new CronogramaDeclarado(modelo.Cronograma.Localidade, null, fases),
            new AvaliacaoDeclarada(etapas, [.. modelo.Avaliacao.CriteriosDesempate], modelo.Avaliacao.Classificacao),
            modelo.Vagas, modelo.Exigencias, modelo.Coleta, modelo.DivulgacaoETaxa, null);
    }
}
