namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que a banca recebeu de uma inscrição: a versão da configuração que a chamada seguiu e a modalidade da convocação.</summary>
public sealed record CadastroDaInscricao(Guid VersaoConfiguracaoId, string ModalidadeDeOrigem);
