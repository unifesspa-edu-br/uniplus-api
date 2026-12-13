namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao.FaseDaRetificacaoDeTeste;

/// <summary>A conferência das partes novas usa o instante e as fases da versão publicada.</summary>
public sealed class ConferenciaDasPartesNovasNoCronogramaTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(-1, true)]
    public void FaseNova_InicioEmRelacaoAoInstante_Confere(int segundos, bool recusada)
    {
        FaseCronograma nova = Fase(1, "NOVA", (Instante.AddSeconds(segundos), Instante.AddDays(1)));
        IReadOnlyList<FieldError> erros = Conferir([], [nova], [], [], Iniciadas());
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(recusada
            ? [("fases[0].inicio", RetificacaoErrorCodes.FaseNovaJaIniciada)] : []);
        if (recusada) { erros.Single().Error.Message.Should().Be("A fase nova precisa começar depois do momento da retificação."); }
    }

    [Fact]
    public void FaseNova_SemInicio_NaoRecusa()
    {
        FaseCronograma nova = ComJanela(SemDataFinal(1, "NOVA", Instante), null, null);
        Conferir([], [nova], [], [], Iniciadas()).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, false, null)]
    [InlineData(true, false, "A etapa nova não pode entrar numa fase que já está em andamento.")]
    [InlineData(true, true, "A etapa nova não pode entrar numa fase que já terminou.")]
    public void EtapaNova_NaFaseDaBase_ConfereSituacao(bool iniciada, bool encerrada, string? mensagem)
    {
        // Pendente com o LT: a recusa na fase em andamento.
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-2), Instante.AddDays(encerrada ? -1 : 1)));
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Etapa", 1, fase.Codigo);
        IReadOnlyList<FieldError> erros = Conferir([fase], [fase], [], [etapa], iniciada ? Iniciadas(fase) : Iniciadas());
        erros.Select(e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(mensagem is null
            ? [] : [("etapas[0].faseCodigo", RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, mensagem)]);
    }

    [Fact]
    public void EtapaNova_EmFaseNovaOuDesconhecida_NaoRecusa()
    {
        FaseCronograma nova = Fase(1, "NOVA");
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Etapa", 1, nova.Codigo);
        EtapaProcesso desconhecida = EtapaComPeso(Guid.CreateVersion7(), "Outra", 1, "DESCONHECIDA");
        Conferir([], [nova], [], [etapa, desconhecida], Iniciadas()).Should().BeEmpty();
    }

    [Fact]
    public void PartesNovas_EExistentesAlteradas_AcumulamNaOrdem()
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-2), Instante.AddDays(2)));
        FaseCronograma nova = Fase(2, "NOVA", (Instante, Instante.AddDays(1)));
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Etapa", 1, fase.Codigo);
        IReadOnlyList<FieldError> erros = Conferir([fase], [nova, ComJanela(fase, Instante.AddDays(-1), Instante.AddDays(1))], [], [etapa], Iniciadas(fase));
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].inicio", RetificacaoErrorCodes.InicioDeFaseIniciadaAlterado),
            ("fases[0].fim", RetificacaoErrorCodes.TerminoDeFaseEmAndamentoAntecipado),
            ("fases[1].inicio", RetificacaoErrorCodes.FaseNovaJaIniciada),
            ("etapas[0].faseCodigo", RetificacaoErrorCodes.EtapaNovaEmFaseIniciada));
    }

    [Fact]
    public void TipoRepetido_ComChaveNova_NaoEstouraEMantemRecusaDaFasePublicada()
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-2), Instante.AddDays(2)), produtos: Preliminar("RESULTADO_PROVA"));
        FaseCronograma nova = RepetirTipo(fase);
        FaseCronograma alterada = ComJanela(fase, Instante.AddDays(-1), fase.Fim);
        Conferir([fase], [nova, alterada], [], [], Iniciadas(fase)).Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].inicio", RetificacaoErrorCodes.InicioDeFaseIniciadaAlterado));
        PisoDoCicloNovo.Preliminares([fase], [], [nova, alterada], [], new HashSet<IdentidadeDoItemDoEdital> { Item(fase, fase.Produtos.Single()) })
            .Should().ContainSingle();
        CronogramaDoProcesso.Do([fase, nova]).ConferirEstrutura().Select(e => e.Error.Code)
            .Should().Contain("ProcessoSeletivo.TipoFaseDuplicado");
    }

    private static FaseCronograma RepetirTipo(FaseCronograma fase) => FaseCronograma.Criar(ChaveDe("nova"),
        OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(2, Inicio: Instante.AddDays(2), Fim: Instante.AddDays(3), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;

    private static IReadOnlyList<FieldError> Conferir(FaseCronograma[] daBase, FaseCronograma[] fases, EtapaProcesso[] etapasDaBase,
        EtapaProcesso[] etapas, FasesIniciadas iniciadas) =>
        ConferenciaDosPrazosDaRetificacao.Conferir(fases, etapas, new AndamentoDasFases(daBase, etapasDaBase, Dados(iniciadas)));
}
