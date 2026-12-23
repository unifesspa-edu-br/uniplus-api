namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class MotivosDaPreAnaliseTests
{
    private const string PreAnalise = "conferencia";

    private static readonly FaseCronograma Analise = Fase("HABILITACAO", PreAnalise);
    private static readonly FaseCronograma SemVinculo = Fase("RECURSO", null);

    [Fact]
    public void Oferecidos_SoOsDesfavoraveisDaAnaliseDocumentalLigada()
    {
        MotivoDeDecisaoDoProcesso ilegivel = Escolha(Analise, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel, "ILEGIVEL");

        IReadOnlyList<MotivoDeDecisaoDoProcesso> oferecidos = Oferecidos(
            ilegivel,
            Escolha(Analise, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Favoravel, "COMPLETO"),
            Escolha(Analise, TipoMotivoDeDecisao.Heteroidentificacao, SentidoDoMotivo.Desfavoravel, "FENOTIPO"),
            Escolha(SemVinculo, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel, "OUTRA_FASE"));

        oferecidos.Should().Equal(ilegivel);
    }

    [Fact]
    public void Oferecidos_SemAnaliseLigadaAPreAnalise_Vazio()
    {
        MotivosDaPreAnalise.Oferecidos(
            [Escolha(SemVinculo, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel, "ILEGIVEL")], PreAnalise, [], [SemVinculo])
            .Should().BeEmpty();
    }

    [Fact]
    public void Oferecidos_MotivoDaFaltaDeEnvio_FicaDeFora()
    {
        MotivoDeDecisaoDoProcesso ilegivel = Escolha(Analise, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel, "ILEGIVEL");
        MotivoDeDecisaoDoProcesso faltaDeEnvio = Escolha(Analise, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Desfavoravel,
            "NAO_ENVIOU", SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo());

        Oferecidos(ilegivel, faltaDeEnvio).Should().Equal(ilegivel);
    }

    private static IReadOnlyList<MotivoDeDecisaoDoProcesso> Oferecidos(params MotivoDeDecisaoDoProcesso[] daVersao) =>
        MotivosDaPreAnalise.Oferecidos(daVersao, PreAnalise, [], [Analise, SemVinculo]);

    private static FaseCronograma Fase(string codigo, string? chaveDaPreAnalise) => FaseCronograma.Criar(
        ChaveLocal.Criar(codigo.ToLowerInvariant()).Value,
        new ModeloDeFase(codigo, 1).Origem(),
        new DecisoesDeCronogramaDaFase(1, null, null, null) { EtapaDePreAnaliseChave = chaveDaPreAnalise },
        new PublicacoesDaFase([], null), []).Value!;

    private static MotivoDeDecisaoDoProcesso Escolha(
        FaseCronograma fase, TipoMotivoDeDecisao tipo, SentidoDoMotivo sentido, string codigo, string? subclassificacao = null) =>
        MotivoDeDecisaoDoProcesso.Copiar(Guid.CreateVersion7(), LugarDaDecisao.DaFase(fase.TipoFaseOrigemId),
            ProcessoParaMotivos.Motivo(tipo, codigo, sentido, subclassificacao), 1, justificativa: null);
}
