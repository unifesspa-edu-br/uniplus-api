namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A fase do resultado preliminar e do definitivo da classificação, conduzida por unidade que não é a dona do processo.</summary>
internal static class FaseDoResultadoDeTeste
{
    private static readonly Guid FaseId = Guid.CreateVersion7();

    private static readonly Guid TipoId = Guid.CreateVersion7();

    private static readonly DateTimeOffset Inicio = DateTimeOffset.UtcNow.AddDays(30);

    internal static readonly ProdutoDaFase Resultado = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);

    internal static readonly ProdutoDaFase Definitivo = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo);

    internal static readonly FaseCronograma Fase = Criar([]);

    /// <summary>A mesma fase com a banca avaliadora da classificação.</summary>
    /// <param name="bancaId">O identificador de uma banca já gravada do processo, de que a designação e o parecer precisam.</param>
    internal static FaseCronograma ComBancaDaClassificacao(Guid bancaId) => Criar([BancaRequerida.ReconstruirDosDadosSalvos(
        ChaveLocal.Criar("classificacao").Value!, bancaId, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AvaliadoraDaClassificacao), [],
        BancasDeTeste.Regra())]);

    internal static FaseCronograma ComRecurso(string chave, string codigo, RegraRecursoFase recurso) => Criar([], chave, codigo, recurso);

    private static FaseCronograma Criar(BancaRequerida[] bancas, string chave = "resultado", string codigo = "RESULTADO", RegraRecursoFase? recurso = null) => FaseCronograma.Reidratar(ChaveLocal.Criar(chave).Value!, FaseId,
        OrigensDoTipoDeFaseDeTeste.Da(TipoId, codigo, OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(99, Inicio, Inicio.AddDays(1), UnidadesDeTeste.Cga),
        new PublicacoesDaFase([Resultado, Definitivo], recurso, ["CLASSIFICACAO"], null), bancas, AssinantesDoResultadoDeTeste.Lista);
}
