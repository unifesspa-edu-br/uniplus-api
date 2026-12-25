namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O voto vigente de um titular da banca. O voto é do lugar do titular, e não da pessoa: o suplente que o substitui vota por
/// esse mesmo lugar.
/// </summary>
/// <param name="DesignacaoDoTitularId">A designação do titular, inclusive quando quem vota é o suplente dele.</param>
/// <param name="Funcao">
/// A função do lugar. O vice que substitui a presidência vota como vice-presidência, salvo quando vota pelo lugar da presidência.
/// O suplente que vota pelo lugar da presidência vota como integrante.
/// </param>
/// <param name="Sentido">Favorável ou desfavorável à pessoa cujo caso a banca vota.</param>
/// <param name="DeQualidade">
/// Se é o voto de quem primeiro votou exercendo a presidência. Ele desempata ainda que outra pessoa a exerça na contagem.
/// </param>
internal sealed record VotoDoTitular(Guid DesignacaoDoTitularId, FuncaoNaBanca Funcao, SentidoDoMotivo Sentido, bool DeQualidade = false);
