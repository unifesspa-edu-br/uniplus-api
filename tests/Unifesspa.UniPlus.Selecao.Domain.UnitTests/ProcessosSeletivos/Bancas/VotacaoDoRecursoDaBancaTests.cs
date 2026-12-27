namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static ApoioDasBancasDoProcesso;

/// <summary>
/// A banca cujo papel julga recurso pode decidir por ato individual, sem declarar a votação do recurso: a unidade escolhe se uma só
/// pessoa decide. A publicação continua exigindo a regra de deliberação de toda banca.
/// </summary>
public sealed class VotacaoDoRecursoDaBancaTests
{
    private const string CodigoDaRecusa = "Banca.RegraDeDeliberacaoObrigatoria";

    private static readonly string[] CamposDaVotacao = ["quorum", "criterio", "desempate", "encerramento"];

    private static RegraDeDeliberacao AtoIndividualSemVotacao() =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;

    private static RegraDeDeliberacao AtoIndividualComVotacao() =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), 3, 1, new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null))).Value!;

    private static TipoDeBancaCopiado ComPapel(PapelDaBanca papel) => TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDeRecursos, papel);

    private static IReadOnlyList<FieldError> RecusasDaFase(PapelDaBanca papel, RegraDeDeliberacao regra) =>
        RecusasDaFase(ComPapel(papel), regra);

    private static IReadOnlyList<FieldError> RecusasDaFase(TipoDeBancaCopiado tipo, RegraDeDeliberacao? regra)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(
            fase: ProcessoConformeFactory.FaseConforme(bancas: [BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, tipo, [], regra)]));

        return ConferenciaDasBancas.ConferirRegrasDeDeliberacao(CronogramaDoProcesso.Do(processo.CronogramaFases), EtapasDoProcesso.Das(processo.Etapas));
    }

    private static IReadOnlyList<FieldError> RecusasDaEtapa(PapelDaBanca papel, RegraDeDeliberacao regra) =>
        RecusasDaEtapa(ComPapel(papel), regra);

    private static IReadOnlyList<FieldError> RecusasDaEtapa(TipoDeBancaCopiado tipo, RegraDeDeliberacao? regra)
    {
        EtapaProcesso etapa = NovaEtapa("Redação", 1);
        ProcessoSeletivo processo = ProcessoComEtapas(null, etapa);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, tipo, regra)]);

        return ConferenciaDasBancas.ConferirRegrasDeDeliberacao(CronogramaDoProcesso.Do(processo.CronogramaFases), EtapasDoProcesso.Das(processo.Etapas));
    }

    [Fact(DisplayName = "A banca da fase que julga recurso e decide por ato individual sem votação é aceita")]
    public void BancaDaFase_JulgaRecursoSemVotacao_Aceita() =>
        RecusasDaFase(PapelDaBanca.JulgaAPrimeiraInstancia, AtoIndividualSemVotacao()).Should().BeEmpty();

    [Fact(DisplayName = "A banca da etapa que julga recurso e decide por ato individual sem votação é aceita")]
    public void BancaDaEtapa_JulgaRecursoSemVotacao_Aceita() =>
        RecusasDaEtapa(PapelDaBanca.JulgaAPrimeiraInstancia, AtoIndividualSemVotacao()).Should().BeEmpty();

    [Fact(DisplayName = "A banca dedicada em ato individual recusa cada campo da votação")]
    public void BancaQueJulgaRecurso_ComVotacaoInteira_RecusaCadaCampo()
    {
        IReadOnlyList<FieldError> fase = RecusasDaFase(PapelDaBanca.JulgaAPrimeiraInstancia, AtoIndividualComVotacao());
        IReadOnlyList<FieldError> etapa = RecusasDaEtapa(PapelDaBanca.JulgaAPrimeiraInstancia, AtoIndividualComVotacao());
        fase.Select(static causa => causa.Error.Code).Should().Equal(CamposDaVotacao.Select(static _ => BancaErrorCodes.VotacaoNaoSeAplica));
        etapa.Select(static causa => causa.Error.Code).Should().Equal(CamposDaVotacao.Select(static _ => BancaErrorCodes.VotacaoNaoSeAplica));
        fase.Select(static causa => causa.Field).Should().Equal(CamposDaVotacao.Select(static campo => $"fases[0].bancasRequeridas[0].regraDeDeliberacao.{campo}"));
        etapa.Select(static causa => causa.Field).Should().Equal(CamposDaVotacao.Select(static campo => $"etapas[0].bancas[0].regraDeDeliberacao.{campo}"));
    }

    [Fact(DisplayName = "A banca de 2ª instância que declara a votação do recurso inteira por ato individual, na fase e na etapa, não é recusada")]
    public void BancaDeSegundaInstancia_ComVotacaoInteira_NaoRecusa()
    {
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.DeSegundaInstancia();

        RecusasDaFase(tipo, AtoIndividualComVotacao()).Should().BeEmpty();
        RecusasDaEtapa(tipo, AtoIndividualComVotacao()).Should().BeEmpty();
    }

    [Theory]
    [InlineData(TipoDeBanca.Entrevista)]
    [InlineData(TipoDeBanca.HomologacaoDasInscricoes)]
    public void BancaAvaliadoraOuDeHomologacao_ComVotacaoInteira_NaoRecusa(TipoDeBanca codigo)
    {
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(codigo);
        RecusasDaFase(tipo, AtoIndividualComVotacao()).Should().BeEmpty();
        RecusasDaEtapa(tipo, AtoIndividualComVotacao()).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca de 2ª instância sem regra de deliberação é recusada por regra de deliberação obrigatória")]
    public void BancaDeSegundaInstancia_SemRegra_RecusaARegraAusente()
    {
        FieldError recusa = RecusasDaFase(TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), null).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("fases[0].bancasRequeridas[0]");
        recusa.Error.Code.Should().Be(CodigoDaRecusa);
        recusa.Error.Message.Should().Be("A banca 'Banca de análise de recursos de 2ª instância 1' da fase 'Resultado final' não declara a regra de deliberação.");
    }

    [Theory(DisplayName = "O papel que não julga recurso decide por ato individual sem votação sem ser recusado")]
    [InlineData(PapelDaBanca.AvaliaOMerito)]
    [InlineData(PapelDaBanca.ImportaAsNotasDoInep)]
    [InlineData(PapelDaBanca.ImportaCandidatos)]
    public void BancaQueNaoJulgaRecurso_AtoIndividualSemVotacao_NaoRecusa(PapelDaBanca papel)
    {
        RecusasDaFase(papel, AtoIndividualSemVotacao()).Should().BeEmpty();
        RecusasDaEtapa(papel, AtoIndividualSemVotacao()).Should().BeEmpty();
    }

    [Fact(DisplayName = "A conferência da publicação não acusa a banca que julga recurso por ato individual sem votação")]
    public void ConferenciaDaPublicacao_JulgaRecursoSemVotacao_NaoAcusa()
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, ComPapel(PapelDaBanca.JulgaAPrimeiraInstancia), [], AtoIndividualSemVotacao());
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: ProcessoConformeFactory.FaseConforme(RegraDeRecurso(), bancas: [banca]));

        CodigosDaConferencia(processo, CorretoresDeTeste.SemConsolidacao).Should().NotContain(CodigoDaRecusa);
    }
}
