namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A chamada que convocou e a versão da configuração do processo que ela segue.</summary>
public sealed record ChamadaDosConvocados(Guid Id, Guid ProcessoSeletivoId, Guid VersaoConfiguracaoId);
