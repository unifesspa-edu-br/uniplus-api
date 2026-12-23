namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

/// <summary>O que o pedido de envio de documento traz de cada campo do arquivo, completo ou não.</summary>
internal sealed record PedidoDeEnvioRecebido(
    Guid? ExigenciaId, string? OcorrenciaId, Guid? ApresentacaoId, string? TipoDeMidia, long? TamanhoBytes);
