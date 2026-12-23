namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que a banca recebeu de uma inscrição: a convocação, a versão da configuração que a chamada seguiu e a modalidade da convocação.</summary>
public sealed record CadastroDaInscricao(Guid ConvocacaoId, Guid VersaoConfiguracaoId, string ModalidadeDeOrigem);
