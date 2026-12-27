namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Acrescenta ao processo de teste a etapa de conferência, com a banca de pré-análise, e faz a etapa de análise apontar para ela.</summary>
internal static class PreAnaliseDeTeste
{
    private const int LimitePorPessoa = 5;

    internal static void Declarar(ProcessoSeletivo processo) => DeclararSobreAFase(processo, "fase");

    /// <summary>A banca de pré-análise confere os formulários da fase informada.</summary>
    internal static void DeclararSobreAFase(ProcessoSeletivo processo, string faseProdutora)
    {
        EtapaProcesso analise = processo.Etapas.Single();
        EtapaProcesso conferencia = EtapaDeConferencia(analise.FaseCodigo, faseProdutora);
        analise.AtualizarDados(
            new IdentificacaoDaEtapa(analise.Nome, analise.Carater, analise.TipoEtapa, analise.Ordem, analise.FaseCodigo,
                new VinculosDaPreAnalise(null, null, conferencia.Chave.Valor)),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null,
                FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.Declarar(processo, conferencia);
        processo.DefinirEtapas([analise, conferencia], CenarioDeDesignacaoParaAutorizacao.ConferenciasComModalidadeAc(
            [.. analise.Bancas.Concat(conferencia.Bancas).Select(banca => banca.Chave)])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    /// <summary>A etapa que já existe passa a ser a da análise documental, sem conferência anterior.</summary>
    internal static void DeclararSoAAnaliseDocumental(ProcessoSeletivo processo) =>
        DefinirComPublicoEBancas(processo, [NaAnaliseDocumental(processo.Etapas.Single())]);

    /// <summary>
    /// A etapa que já existe passa a ser a da análise documental, e as da heteroidentificação e da avaliação biopsicossocial entram
    /// ligadas à mesma pré-análise.
    /// </summary>
    /// <returns>A etapa da avaliação biopsicossocial.</returns>
    internal static EtapaProcesso DeclararComAsTresBancas(ProcessoSeletivo processo)
    {
        EtapaProcesso analise = NaAnaliseDocumental(processo.Etapas.Single());
        Declarar(processo);
        string preAnalise = analise.EtapaDePreAnaliseChave!;
        EtapaProcesso biopsicossocial = EtapaLigada(4, "biopsicossocial", TipoDeBanca.AvaliacaoBiopsicossocial, analise.FaseCodigo, preAnalise);
        DefinirComPublicoEBancas(processo, [.. processo.Etapas,
            EtapaLigada(3, "heteroidentificacao", TipoDeBanca.Heteroidentificacao, analise.FaseCodigo, preAnalise), biopsicossocial]);
        return biopsicossocial;
    }

    /// <summary>Acrescenta, na fase informada, a etapa com a banca que decide, ligada à mesma pré-análise.</summary>
    internal static void AcrescentarAnalise(ProcessoSeletivo processo, BancaDaEtapa banca, string faseCodigo)
    {
        string preAnalise = processo.Etapas.Select(static etapa => etapa.EtapaDePreAnaliseChave).First(static chave => chave is not null)!;
        EtapaProcesso analise = EtapaLigada(3, "analise_da_habilitacao", TipoDeBanca.Entrevista, faseCodigo, preAnalise);
        analise.DefinirBancas([banca]);
        if (banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.AnaliseDocumental))
        {
            analise.DefinirTiposDeDecisao([TipoMotivoDeDecisao.AnaliseDocumental.Codigo()]).IsSuccess.Should().BeTrue();
        }

        PublicoDasEtapasDeTeste.Declarar(processo, analise, "MODALIDADE_CONVOCACAO");
        Result definidas = processo.DefinirEtapas([.. processo.Etapas, analise], CenarioDeDesignacaoParaAutorizacao.ConferenciasComModalidadeAc(
            processo.Etapas.Append(analise).SelectMany(static etapa => etapa.Bancas).Select(static declarada => declarada.Chave)));
        definidas.IsSuccess.Should().BeTrue(definidas.Error?.Message);
    }

    private static EtapaProcesso NaAnaliseDocumental(EtapaProcesso etapa)
    {
        etapa.DefinirBancas([Banca("banca_analise", TipoDeBanca.AnaliseDocumental)]);
        etapa.DefinirTiposDeDecisao([TipoMotivoDeDecisao.AnaliseDocumental.Codigo()]).IsSuccess.Should().BeTrue();
        return etapa;
    }

    private static void DefinirComPublicoEBancas(ProcessoSeletivo processo, EtapaProcesso[] etapas)
    {
        foreach (EtapaProcesso etapa in etapas)
        {
            PublicoDasEtapasDeTeste.Declarar(processo, etapa, "MODALIDADE_CONVOCACAO");
        }

        Result definidas = processo.DefinirEtapas(etapas, CenarioDeDesignacaoParaAutorizacao.ConferenciasComModalidadeAc(
            etapas.SelectMany(static etapa => etapa.Bancas).Select(static banca => banca.Chave)));
        definidas.IsSuccess.Should().BeTrue(definidas.Error?.Message);
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    private static EtapaProcesso EtapaLigada(int ordem, string chave, TipoDeBanca banca, string? faseCodigo, string preAnalise)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "AVALIACAO_DE_TESTE", "Avaliação de teste", admitePontuacao: false,
            admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar(chave).Value!,
            new IdentificacaoDaEtapa(banca.Rotulo(), CaraterEtapa.Eliminatoria, tipo, ordem, faseCodigo, new VinculosDaPreAnalise(null, null, preAnalise)),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        etapa.DefinirBancas([Banca($"banca_{chave}", banca)]);
        return etapa;
    }

    private static BancaDaEtapa Banca(string chave, TipoDeBanca tipo) => BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value!,
        TiposDeBancaCopiadosDeTeste.De(tipo, Guid.CreateVersion7()), RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);

    private static EtapaProcesso EtapaDeConferencia(string? faseCodigo, string faseProdutora)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONFERENCIA_DOCUMENTAL",
            "Conferência documental", new(false, false, false, false, true)).Value!;
        EtapaProcesso conferencia = EtapaProcesso.Criar(ChaveLocal.Criar("conferir").Value!,
            new IdentificacaoDaEtapa("Conferência documental", CaraterEtapa.Conferencia, tipo, 2, faseCodigo,
                new VinculosDaPreAnalise(faseProdutora, null, null)),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        conferencia.DefinirBancas([BancaDePreAnalise()]);
        return conferencia;
    }

    private static BancaDaEtapa BancaDePreAnalise()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca_pre_analise").Value!,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio, Guid.CreateVersion7()),
            RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
                ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);
        banca.DeclararDistribuicaoDosCadastros(LimitePorPessoa, "ESCOLHA_DO_AVALIADOR", "Conferência documental").IsSuccess.Should().BeTrue();
        return banca;
    }
}
