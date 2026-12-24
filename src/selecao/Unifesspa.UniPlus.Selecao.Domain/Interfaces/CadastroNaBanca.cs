namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A avaliação de um cadastro da banca, a chamada dele e a versão da configuração que ela segue.</summary>
public sealed record CadastroNaBanca(AvaliacaoDaConvocacao Avaliacao, Guid VersaoConfiguracaoId, Guid ChamadaId);
