namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se compara com uma confirmação para saber se ela ainda vale.</summary>
/// <param name="UltimoArquivoRecebidoEm">Nulo quando nenhum arquivo do INEP foi recebido na etapa.</param>
/// <param name="UltimoConflitoDecididoEm">Nulo quando nenhum conflito do INEP foi decidido na etapa.</param>
/// <param name="UltimoEnvioGeradoEm">Nulo quando nenhum envio ao INEP foi gerado na etapa.</param>
/// <param name="FimDasInscricoes">O fim do período de inscrições na versão vigente da configuração.</param>
public sealed record DadosAtuaisDaImportacaoDasNotas(
    DateTimeOffset? UltimoArquivoRecebidoEm, DateTimeOffset? UltimoConflitoDecididoEm, DateTimeOffset? UltimoEnvioGeradoEm,
    DateTimeOffset FimDasInscricoes);
