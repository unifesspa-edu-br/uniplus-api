namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O voto vigente de um titular da banca. O voto é do lugar do titular, e não da pessoa: o suplente que o substitui vota por
/// esse mesmo lugar.
/// </summary>
/// <param name="DesignacaoDoTitularId">A designação do titular, inclusive quando quem vota é o suplente dele.</param>
/// <param name="Funcao">
/// A função do lugar. No lugar da presidência há uma exceção: só a própria presidência titular vota como presidência, e o
/// suplente que ocupa esse lugar vota como integrante. O vice vota como vice-presidência, mesmo quando a substitui.
/// </param>
/// <param name="Sentido">Favorável ou desfavorável à pessoa que recorreu.</param>
internal sealed record VotoDoTitular(Guid DesignacaoDoTitularId, FuncaoNaBanca Funcao, SentidoDoMotivo Sentido);
