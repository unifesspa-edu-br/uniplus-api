namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma fase e uma etapa fictícias, cada uma com o resultado preliminar e o definitivo, de identidades fixas para que
/// os testes conferam a ordem e o conteúdo gravados por valor.
/// </summary>
internal static class CronogramaComPreliminaresDeTeste
{
    internal const string AtoPreliminarDaFase = "RESULTADO_PRELIMINAR_CLASSIFICACAO";
    internal const string AtoPreliminarDaEtapa = "RESULTADO_PRELIMINAR_PROVA";
    internal static readonly Guid OrigemDaFase = new("4444dddd-0000-4000-8000-000000000001");
    internal static readonly Guid IdDaEtapa = new("5555eeee-0000-4000-8000-000000000001");

    internal static FaseCronograma Fase() => FaseCronograma.Reidratar(
        ChaveLocal.Criar("fase").Value!,
        new Guid("6666aaaa-0000-4000-8000-000000000001"),
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: OrigemDaFase, codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital,
            agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComNome("Resultado final"),
        new DecisoesDeCronogramaDaFase(Ordem: 1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(
            Produtos:
            [
                ProdutoDaFase.Reidratar(new Guid("7777bbbb-0000-4000-8000-000000000001"), AtoPreliminarDaFase, PapelDaPublicacaoPrevista.Preliminar),
                ProdutoDaFase.Reidratar(new Guid("7777bbbb-0000-4000-8000-000000000002"), "RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo),
            ],
            RegraRecurso: null),
        bancasRequeridas: []);

    internal static EtapaProcesso Etapa()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA", "Prova", true, true, false, false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Reidratar(
            ChaveLocal.Criar("etapa_prova").Value!,
            IdDaEtapa,
            new IdentificacaoDaEtapa("Prova", CaraterEtapa.Classificatoria, tipo, 1, null),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, 10m, null, FormaDeAvaliacao.Objetiva, null, null),
            null);
        etapa.DefinirProdutos([
            ProdutoDaEtapa.Reidratar(new Guid("8888cccc-0000-4000-8000-000000000001"), AtoPreliminarDaEtapa, PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Reidratar(new Guid("8888cccc-0000-4000-8000-000000000002"), "RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();
        return etapa;
    }

    internal static IdentidadeDoItemDoEdital PreliminarDaFase(FaseCronograma fase) =>
        IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single(static p => p.AtoCodigo == AtoPreliminarDaFase));

    internal static IdentidadeDoItemDoEdital PreliminarDaEtapa(EtapaProcesso etapa) =>
        IdentidadeDoItemDoEdital.DaEtapa(etapa, etapa.Produtos.Single(static p => p.AtoCodigo == AtoPreliminarDaEtapa));
}
