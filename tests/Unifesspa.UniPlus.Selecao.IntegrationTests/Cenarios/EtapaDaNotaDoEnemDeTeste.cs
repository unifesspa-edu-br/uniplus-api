namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A etapa cuja nota vem do ENEM, que a regra de homologação precisa ter no processo para confirmar o retorno do INEP, e a
/// classificação pelos pesos por área do ENEM que essa etapa exige.
/// </summary>
internal static class EtapaDaNotaDoEnemDeTeste
{
    private static readonly Guid TipoDaEtapaOrigemId = new("019fee1e-7000-7000-8000-000000000004");

    /// <summary>A etapa com a nota do ENEM, com identificador novo.</summary>
    internal static EtapaProcesso Criar(string chave, int ordem, string faseCodigo) =>
        EtapaProcesso.Criar(ChaveLocal.Criar(chave).Value!, Identificacao(ordem, faseCodigo), Avaliacao()).Value!;

    /// <summary>A etapa com a nota do ENEM, com o identificador dado, para o processo cujos bytes congelados precisam ser os mesmos a cada montagem.</summary>
    internal static EtapaProcesso Reidratar(string chave, Guid id, int ordem, string faseCodigo) =>
        EtapaProcesso.Reidratar(ChaveLocal.Criar(chave).Value!, id, Identificacao(ordem, faseCodigo), Avaliacao(), itens: null);

    /// <summary>A média ponderada com o quadro de pesos por área do ENEM, a única classificação com que a etapa da nota do ENEM convive.</summary>
    internal static ConfiguracaoClassificacao ClassificacaoPelosPesosDoEnem() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo(), 'b'),
        RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo(), 'c'),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'd'),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
        EscalaNotaFinal = 100m,
    }).Value!;

    private static IdentificacaoDaEtapa Identificacao(int ordem, string faseCodigo) => new(
        Nome: "Nota do ENEM",
        Carater: CaraterEtapa.Classificatoria,
        TipoEtapa: TipoEtapaSnapshot.Criar(TipoDaEtapaOrigemId, "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!,
        Ordem: ordem,
        FaseCodigo: faseCodigo);

    private static DeclaracaoDaAvaliacaoDaEtapa Avaliacao() => new(
        Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null);

    private static ReferenciaRegra Regra(string codigo, char semente) => ReferenciaRegra.De(codigo, "v1", new string(semente, 64));
}
