namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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
