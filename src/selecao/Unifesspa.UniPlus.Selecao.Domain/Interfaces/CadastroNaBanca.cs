namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A avaliação de um cadastro da banca, a versão da configuração que a chamada dele segue, essa chamada e a convocação a avaliar.</summary>
public sealed record CadastroNaBanca(
    AvaliacaoDaConvocacao Avaliacao, Guid VersaoConfiguracaoId, Guid ChamadaId, Guid ConvocacaoId, Guid InscricaoId);
