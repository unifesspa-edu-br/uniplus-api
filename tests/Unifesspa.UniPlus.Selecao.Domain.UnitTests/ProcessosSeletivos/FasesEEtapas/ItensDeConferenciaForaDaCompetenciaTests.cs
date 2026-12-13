namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

/// <summary>O item de conferência só pode declarar modalidades que a própria banca atende; sem declaração do item ou da banca, nada é recusado.</summary>
public sealed class ItensDeConferenciaForaDaCompetenciaTests
{
    private static ModalidadeDaConvocacaoCopiada Copia(string codigo) => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7());

    private static ItemDeConferencia Item(string chave, int posicao, params string[]? modalidades) =>
        ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value, "Verificar.", posicao, modalidades is null ? null : [.. modalidades.Select(Copia)]);

    private static BancaDaEtapa DaEtapa(string[]? daBanca, params ItemDeConferencia[] itens)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(
            ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
            BancasDeTeste.Regra());
        if (daBanca is not null)
        {
            banca.DeclararModalidades([.. daBanca.Select(Copia)]);
        }

        banca.DeclararItensDeConferencia(itens);

        return banca;
    }

    private static BancaRequerida DaFase(string[] daBanca, params ItemDeConferencia[] itens)
    {
        BancaRequerida banca = BancaRequerida.Criar(
            ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
            [],
            BancasDeTeste.Regra());
        banca.DeclararModalidades([.. daBanca.Select(Copia)]);
        banca.DeclararItensDeConferencia(itens);

        return banca;
    }

    private static IReadOnlyList<FieldError> ConferirEtapa(params BancaDaEtapa[] bancas) =>
        ConferenciaDosItensDeConferencia.Conferir(Fases(new ModeloDeFase("AVALIACAO", 1)), Etapas(EtapaNaFase("AVALIACAO") with { Bancas = bancas }));

    [Fact(DisplayName = "Item dentro da competência da banca, ou sem declaração, não gera causa")]
    public void DentroDaCompetencia_SemCausa() =>
        ConferirEtapa(DaEtapa(["AC", "AC_PCD"], Item("a", 1, "AC"), Item("b", 2, null!), Item("c", 3, "AC", "AC_PCD"))).Should().BeEmpty();

    [Fact(DisplayName = "A banca sem declaração atende todas, e o item pode citar qualquer modalidade")]
    public void BancaSemFiltro_AceitaQualquerModalidadeNoItem() =>
        ConferirEtapa(DaEtapa(null, Item("a", 1, "LI_EP"))).Should().BeEmpty();

    [Fact(DisplayName = "A modalidade do item que a banca não atende é recusada na posição dela, com o código e a banca citados")]
    public void ForaDaCompetencia_Recusa()
    {
        FieldError causa = ConferirEtapa(DaEtapa(["AC"], Item("a", 1, "AC"), Item("b", 2, "AC", "LI_EP"))).Should().ContainSingle().Subject;

        causa.Field.Should().Be("etapas[0].bancas[0].itensDeConferencia[1].modalidadesDaConvocacao[1]");
        causa.Error.Code.Should().Be(BancaErrorCodes.ModalidadeDoItemForaDaCompetencia);
        causa.Error.Message.Should().Contain("LI_EP").And.EndWith("Selecione modalidades atendidas pela própria banca.");
    }

    [Fact(DisplayName = "O item declarado vazio não se aplica a nenhuma modalidade e nunca está fora da competência")]
    public void ItemVazio_SemCausa() => ConferirEtapa(DaEtapa(["AC"], Item("a", 1))).Should().BeEmpty();

    [Fact(DisplayName = "A banca declarada vazia não atende nenhuma modalidade, e qualquer modalidade do item é recusada")]
    public void BancaVazia_RecusaTodasAsDoItem() =>
        ConferirEtapa(DaEtapa([], Item("a", 1, "AC", "AC_PCD"))).Select(static causa => causa.Field).Should().Equal(
            "etapas[0].bancas[0].itensDeConferencia[0].modalidadesDaConvocacao[0]", "etapas[0].bancas[0].itensDeConferencia[0].modalidadesDaConvocacao[1]");

    [Fact(DisplayName = "A banca da fase é conferida do mesmo jeito, e a causa aponta a lista de bancas requeridas da fase")]
    public void BancaDaFase_Recusa()
    {
        IReadOnlyList<FieldError> causas = ConferenciaDosItensDeConferencia.Conferir(
            Fases(new ModeloDeFase("AVALIACAO", 1) { Bancas = [DaFase(["AC"], Item("a", 1, "AC_PCD"))] }), Etapas());

        causas.Should().ContainSingle().Which.Field.Should().Be("fases[0].bancasRequeridas[0].itensDeConferencia[0].modalidadesDaConvocacao[0]");
    }

    [Fact(DisplayName = "As causas das fases saem antes das das etapas")]
    public void FasesAntesDasEtapas()
    {
        IReadOnlyList<FieldError> causas = ConferenciaDosItensDeConferencia.Conferir(
            Fases(new ModeloDeFase("AVALIACAO", 1) { Bancas = [DaFase(["AC"], Item("a", 1, "AC_PCD"))] }),
            Etapas(EtapaNaFase("AVALIACAO") with { Bancas = [DaEtapa(["AC"], Item("b", 1, "AC_PCD"))] }));

        causas.Select(static causa => causa.Field).Should().Equal(
            "fases[0].bancasRequeridas[0].itensDeConferencia[0].modalidadesDaConvocacao[0]", "etapas[0].bancas[0].itensDeConferencia[0].modalidadesDaConvocacao[0]");
    }
}
