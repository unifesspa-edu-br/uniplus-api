namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A fase do resultado preliminar e do definitivo da classificação, conduzida por unidade que não é a dona do processo.</summary>
internal static class FaseDoResultadoDeTeste
{
    internal static readonly ProdutoDaFase Resultado = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);

    internal static readonly ProdutoDaFase Definitivo = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo);

    internal static readonly FaseCronograma Fase = FaseCronograma.Reidratar(ChaveLocal.Criar("resultado").Value!, Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(99, DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow.AddDays(31), UnidadesDeTeste.Cga),
        new PublicacoesDaFase([Resultado, Definitivo], null, ["CLASSIFICACAO"], null), [], null);
}
