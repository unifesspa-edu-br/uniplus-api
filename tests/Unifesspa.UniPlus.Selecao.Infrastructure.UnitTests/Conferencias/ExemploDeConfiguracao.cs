namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Agregado mínimo e conforme, só para que os codecs tenham o que codificar nos testes. O corpus <b>rico</b> — o que prova a reidratação — vive nos testes de
/// integração; aqui o que se verifica é a <b>forma que o codec emite</b>, não o conteúdo.
/// </summary>
internal static class ExemploDeConfiguracao
{
    private static ReferenciaRegra Regra(string codigo, char semente) =>
        ReferenciaRegra.De(codigo, "v1", new string(semente, 64));

    internal static EntradaCanonicalizacao Entrada() => EntradaComAtendimento(AtendimentoEspecializado.Criar([], [], []).Value!);

    /// <summary>O processo sem nenhum atendimento especializado declarado: o estado em que a retificação mantém a ausência da versão vigente.</summary>
    internal static EntradaCanonicalizacao EntradaSemAtendimento() => EntradaComAtendimento(null);

    private static EntradaCanonicalizacao EntradaComAtendimento(AtendimentoEspecializado? atendimento)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS Exemplo", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

        DefinirEtapa(processo);
        DefinirCronograma(processo);
        DefinirAtendimento(processo, atendimento);
        DefinirVagas(processo);
        DefinirClassificacao(processo);

        return new EntradaCanonicalizacao(processo, DadosDoEdital(), new string('a', 64), FusoInstitucional.ZoneId, Retificacao: null, Conformidade: null, DadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada());
    }

    private static void DefinirAtendimento(ProcessoSeletivo processo, AtendimentoEspecializado? atendimento)
    {
        if (atendimento is not null)
        {
            processo.DefinirAtendimentoEspecializado(atendimento);
        }
    }

    private static DadosEdital DadosDoEdital() => DadosEdital.Criar(
        numero: "001/2026",
        periodoInscricaoInicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
        periodoInscricaoFim: new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)),
        documentoEditalId: new Guid("33333333-3333-3333-3333-333333333333")).Value!;

    private static void DefinirEtapa(ProcessoSeletivo processo)
    {
        processo.DefinirEtapas([
            EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
                new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: null),
                new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!,
        ], new([]));
    }

    private static void DefinirCronograma(ProcessoSeletivo processo)
    {
        // Cronograma mínimo: UMA fase satisfaz as duas exigências do corpus —
        // AgrupaEtapas (há etapa acima) e ProduzResultado (há vagas ofertadas abaixo).
        processo.DefinirCronogramaFases([
            FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
                OrigensDoTipoDeFaseDeTeste.Da(
                    origemId: new Guid("44444444-4444-4444-4444-444444444444"), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false,
                    coletaInscricao: false, coletaSolicitacaoIsencao: false).ComNome("Resultado final"),
                new DecisoesDeCronogramaDaFase(
                    Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
                new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
                bancasRequeridas: []).Value!,
        ], [], new([]));
    }

    private static void DefinirVagas(ProcessoSeletivo processo)
    {
        processo.DefinirDistribuicaoVagas([
            ConfiguracaoDistribuicaoVagas.Criar(new Guid("11111111-1111-1111-1111-111111111111"),
                new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), 'a'), Modalidades = [
                    ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Id = new Guid("22222222-2222-2222-2222-222222222222"), RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!,
                ] },
                new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!,
        ], DadosDeModalidadeDeTeste.DoCatalogo);
    }

    private static void DefinirClassificacao(ProcessoSeletivo processo)
    {
        processo.DefinirClassificacao(ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), 'b'),
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
        }).Value!);
        processo.DefinirOpcoesDeCurso(new(1, false));
    }
}
