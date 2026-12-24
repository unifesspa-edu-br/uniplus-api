namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Uma chamada que encaminhou convocações à banca.</summary>
/// <param name="VersaoConfiguracaoId">A versão da configuração que rege a chamada.</param>
public sealed record ChamadaNaBanca(Guid VersaoConfiguracaoId);
