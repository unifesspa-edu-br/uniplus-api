namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDoDesempatePorAreaEnem
{
    internal static ProcessoSeletivo NovoProcesso() =>
        ProcessoSeletivo.Criar("PS ENEM 2027", TiposDeProcessoDeTeste.IndigenaEQuilombola, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    internal static ReferenciaRegra Regra(string codigo, char semente) =>
        ReferenciaRegra.De(codigo, "v1", new string(semente, 64));

    internal static CriterioDesempate PorArea(int ordem, params string[] areas) =>
        CriterioDesempate.Criar(ordem, Regra(RegraDeDesempate.MaiorNotaPorAreaDoEnem.Codigo(), 'e'), new ParametrosDesempateMaiorNotaAreaEnem(areas)).Value!;

    internal static CriterioDesempate MaiorIdade(int ordem) =>
        CriterioDesempate.Criar(ordem, Regra(RegraDeDesempate.MaiorIdade.Codigo(), 'f'), new ParametrosDesempateMaiorIdade()).Value!;

    internal static ConfiguracaoClassificacao ClassificacaoEnem(IReadOnlyList<GrupoPesoAreaEnemCongelado>? quadro = null) =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo(), 'a'),
            RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo(), 'b'),
            CasasArredondamento = 2,
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
            QuadroPesoAreaEnem = quadro ?? QuadroPesoAreaEnemDeTeste.Completo(),
            EscalaNotaFinal = 100m,
        }).Value!;

    internal static ConfiguracaoClassificacao ClassificacaoSemEnem() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo(), 'a'),
            RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo(), 'b'),
            CasasArredondamento = 2,
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
            EscalaNotaFinal = 100m,
        }).Value!;

    internal static ConfiguracaoClassificacao ClassificacaoImportadaDoEnem() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), 'a'),
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
            BaseadoEmEnem = true,
        }).Value!;

    internal static ConfiguracaoClassificacao ClassificacaoImportadaSemEnem() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), 'a'),
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
        }).Value!;

    /// <summary>Quadro em que um dos grupos não tem a área de Matemática.</summary>
    internal static IReadOnlyList<GrupoPesoAreaEnemCongelado> QuadroComGrupoSemMatematica() =>
    [
        QuadroPesoAreaEnemDeTeste.Grupo("HUMANISTICA_I", "Humanística I"),
        GrupoPesoAreaEnemCongelado.Criar(
            "TECNOLOGICA",
            "Tecnológica",
            "Resolução nº 805/2024/Consepe – Anexo I",
            [
                ("REDACAO", "Redação", 2.00m, 400m),
                ("LINGUAGENS", "Linguagens e suas Tecnologias", 1.00m, null),
            ]).Value!,
    ];

    /// <summary>O processo passa a declarar, pela gravação das etapas, uma etapa cuja nota vem do ENEM, depois das que já tinha.</summary>
    internal static void DeclararEtapaDeNotaDoEnem(ProcessoSeletivo processo)
    {
        Result gravacao = processo.DefinirEtapas([.. processo.Etapas, EtapaDeNotaDoEnem(processo.Etapas.Count + 1)], new([]));

        gravacao.IsSuccess.Should().BeTrue(string.Join("; ", gravacao.Errors.Select(static e => e.Error.Code)));
    }

    private static EtapaProcesso EtapaDeNotaDoEnem(int ordem) => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Nota do ENEM", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, Ordem: ordem, FaseCodigo: null),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
}
