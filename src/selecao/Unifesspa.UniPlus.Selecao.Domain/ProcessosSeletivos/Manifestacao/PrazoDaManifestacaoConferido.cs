namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>A chamada e o período que passaram por todas as conferências e podem ser gravados.</summary>
public sealed record PrazoDaManifestacaoConferido(NumeroDaChamada NumeroDaChamada, PeriodoDaManifestacao Periodo);
