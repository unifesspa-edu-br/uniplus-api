namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O que o julgamento precisa saber do prazo em que a decisão foi contestada.</summary>
/// <param name="FimExclusivo">Primeiro instante em que o recurso não é mais aceito e a banca já pode julgar.</param>
/// <param name="VersaoConfiguracaoId">A versão da configuração do processo que rege o prazo.</param>
public sealed record PrazoDaDecisaoRecorrida(DateTimeOffset FimExclusivo, Guid VersaoConfiguracaoId);
