namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FaseDaRetificacaoDeTeste;

public sealed class PreAnaliseNaRetificacaoTests
{
    private static FaseCronograma ComChave(FaseCronograma fase, string? chave, DateTimeOffset? inicio = null) =>
        FaseCronograma.Criar(fase.Chave,
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
            new DecisoesDeCronogramaDaFase(fase.Ordem, inicio ?? fase.Inicio, fase.Fim, UnidadesDeTeste.Ceps) { EtapaDePreAnaliseChave = chave },
            new PublicacoesDaFase([.. fase.Produtos], null), []).Value!;

    private static IReadOnlyList<FieldError> Conferir(FaseCronograma anterior, FaseCronograma nova, bool iniciada) =>
        ConferenciaDosPrazosDaRetificacao.Conferir([nova], [], new AndamentoDasFases([anterior], [], Dados(iniciada ? Iniciadas(anterior) : Iniciadas())));

    [Theory]
    [InlineData(null, "conferir")]
    [InlineData("outra", "conferir")]
    [InlineData("conferir", null)]
    public void FaseFutura_ChaveAlterada_Aceita(string? anterior, string? nova)
    {
        FaseCronograma fase = ComChave(Fase(1, "PROVA"), anterior);
        Conferir(fase, ComChave(fase, nova), false).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(-10, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    public void FaseIniciada_ChaveAlterada_Recusa(int fim, string codigo)
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-20), Instante.AddDays(fim)));
        FieldError recusa = Conferir(fase, ComChave(fase, "conferir"), true).Should().ContainSingle().Which;
        (recusa.Field, recusa.Error.Code).Should().Be(("fases[0].etapaDePreAnaliseChave", codigo));
    }

    [Fact]
    public void FaseIniciada_ChaveIgual_Aceita()
    {
        FaseCronograma fase = ComChave(Fase(1, "PROVA", (Instante.AddDays(-2), Instante.AddDays(2))), "conferir");
        Conferir(fase, ComChave(fase, "conferir"), true).Should().BeEmpty();
    }

    [Fact]
    public void FaseNova_ChaveDeclarada_Aceita()
    {
        FaseCronograma fase = ComChave(Fase(1, "PROVA"), "conferir");
        ConferenciaDosPrazosDaRetificacao.Conferir([fase], [], new AndamentoDasFases([], [], Dados(Iniciadas()))).Should().BeEmpty();
    }

    [Fact]
    public void FaseIniciada_ChaveEInicioAlterados_Acumula()
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-2), Instante.AddDays(2)));
        Conferir(fase, ComChave(fase, "conferir", Instante.AddDays(-1)), true)
            .Select(static e => (e.Field, e.Error.Code)).Should().Equal(
                ("fases[0].inicio", RetificacaoErrorCodes.InicioDeFaseIniciadaAlterado),
                ("fases[0].etapaDePreAnaliseChave", RetificacaoErrorCodes.FaseEmAndamentoAlterada));
    }

    [Fact]
    public void DiferencaDaChaveDaFase_PassaPeloFiltroDeAlteracoes()
    {
        AlteracoesDoDocumento.Alteracao alteracao = new("/cronograma/fases", "prova", "etapaDePreAnaliseChave", "/cronograma/fases/0/etapaDePreAnaliseChave", TipoDaAlteracao.CampoAlterado);
        AlteracoesAceitasNaRetificacao.Conferir(new AlteracoesDoDocumento([alteracao])).Should().BeEmpty();
    }
}
