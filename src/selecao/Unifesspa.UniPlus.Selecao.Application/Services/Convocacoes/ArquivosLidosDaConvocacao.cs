namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// Os arquivos das convocações da inscrição, lidos com a permissão do formulário pedido, o instante dessa leitura e a recusa
/// do prazo do formulário nele.
/// </summary>
internal sealed record ArquivosLidosDaConvocacao(
    ArquivosDaInscricao Arquivos, CorrecoesDaInscricao Correcoes, DateTimeOffset Instante, DomainError? ForaDoPrazo);
