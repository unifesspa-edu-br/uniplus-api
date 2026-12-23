namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A avaliação de um cadastro da banca e a versão da configuração que a chamada dele segue.</summary>
public sealed record CadastroNaBanca(AvaliacaoDaConvocacao Avaliacao, Guid VersaoConfiguracaoId);
