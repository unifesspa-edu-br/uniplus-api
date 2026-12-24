namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>A chamada que convocou, o número dela e a versão da configuração do processo que ela segue.</summary>
public sealed record ChamadaDosConvocados(Guid Id, NumeroDaChamada Numero, Guid ProcessoSeletivoId, Guid VersaoConfiguracaoId);
