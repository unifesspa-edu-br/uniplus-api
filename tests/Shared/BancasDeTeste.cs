namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Chaves;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas e regras de deliberação que o processo publicável de teste declara.</summary>
internal static class BancasDeTeste
{
    private static readonly Guid OrigemDoTipoDeRecursos = new("0197d6f0-0000-7000-8000-00000000b4c0");

    /// <summary>Maioria simples, 3 titulares, quórum 2, a presidência desempata e encerra no quórum.</summary>
    public static RegraDeDeliberacao Regra() => Regra(integrantes: 3, quorum: 2);

    public static RegraDeDeliberacao Regra(int integrantes, int quorum) => Regra(integrantes, quorum, EncerramentoDaVotacao.PresidenciaNoQuorum);

    /// <summary>Maioria simples, 3 titulares, e a votação se encerra com o voto de todos.</summary>
    public static RegraDeDeliberacao RegraComVotoDeTodos() => Regra(integrantes: 3, quorum: 3, EncerramentoDaVotacao.TodosOsTitulares);

    private static RegraDeDeliberacao Regra(int integrantes, int quorum, EncerramentoDaVotacao encerramento) =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), integrantes, Suplentes: 0, new(quorum,
            CriterioDeVotacao.MaioriaSimples.Codigo(),
            integrantes > 1 ? DesempateDaVotacao.VotoDaPresidencia.Codigo() : null,
            encerramento.Codigo(), SemUnanimidade: null))).Value!;

    /// <summary>A banca de análise de recursos da fase, com a regra de deliberação declarada.</summary>
    public static BancaRequerida DeRecursosDaFase(RegraDeDeliberacao? regra = null) =>
        BancaRequerida.Criar(Chave(TipoDeBanca.AnaliseDeRecursos), TiposDeBancaCopiadosDeTeste.DeRecursos(OrigemDoTipoDeRecursos), [], regra ?? Regra());

    /// <summary>A banca de análise de recursos de 2ª instância da fase, com a regra de deliberação declarada.</summary>
    public static BancaRequerida DeSegundaInstanciaDaFase() =>
        BancaRequerida.Criar(Chave(TipoDeBanca.AnaliseDeRecursosDeSegundaInstancia), TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), [], Regra());

    /// <summary>A banca de análise de recursos da etapa, com a regra de deliberação declarada.</summary>
    public static BancaDaEtapa DeRecursosDaEtapa(RegraDeDeliberacao? regra = null) =>
        BancaDaEtapa.Criar(Chave(TipoDeBanca.AnaliseDeRecursos), TiposDeBancaCopiadosDeTeste.DeRecursos(OrigemDoTipoDeRecursos), regra ?? Regra());

    /// <summary>A banca de homologação das inscrições da fase, com a regra de deliberação declarada.</summary>
    public static BancaRequerida DaHomologacaoDasInscricoesDaFase() => DaFase(TipoDeBanca.HomologacaoDasInscricoes);

    /// <summary>Uma banca da fase do tipo pedido, com a regra de deliberação declarada.</summary>
    public static BancaRequerida DaFase(TipoDeBanca tipo) => DaFase(tipo, Chave(tipo));

    /// <summary>Uma banca da etapa do tipo pedido, com a regra de deliberação declarada.</summary>
    public static BancaDaEtapa DaEtapa(TipoDeBanca tipo) => DaEtapa(tipo, Chave(tipo));

    /// <summary>Uma banca da fase com chave local explícita.</summary>
    public static BancaRequerida DaFase(TipoDeBanca tipo, ChaveLocal chave) => BancaRequerida.Criar(chave, TiposDeBancaCopiadosDeTeste.De(tipo), [], Regra());

    /// <summary>Uma banca da etapa com chave local explícita.</summary>
    public static BancaDaEtapa DaEtapa(TipoDeBanca tipo, ChaveLocal chave) => BancaDaEtapa.Criar(chave, TiposDeBancaCopiadosDeTeste.De(tipo), Regra());

    /// <summary>Uma banca da fase com o papel pedido, diferente do habitual do tipo.</summary>
    public static BancaRequerida DaFase(TipoDeBanca tipo, ChaveLocal chave, PapelDaBanca papel) =>
        BancaRequerida.Criar(chave, TiposDeBancaCopiadosDeTeste.Com(tipo, papel), [], Regra());

    public static BancaRequerida DaFase(TipoDeBanca tipo, ChaveLocal chave, bool exige, IReadOnlyList<CategoriaJulgada> categorias) =>
        BancaRequerida.Criar(chave, TiposDeBancaCopiadosDeTeste.Com(tipo, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: exige), categorias, Regra());

    public static BancaDaEtapa DaEtapa(TipoDeBanca tipo, ChaveLocal chave, bool exige) =>
        BancaDaEtapa.Criar(chave, TiposDeBancaCopiadosDeTeste.Com(tipo, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: exige), Regra());

    private static ChaveLocal Chave(TipoDeBanca tipo) => FormacaoDeChaveLocal.Formar("banca", tipo.Codigo(), new ChavesEmUso());
}
