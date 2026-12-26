namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Kernel.Results;

/// <summary>
/// O pedido de envio de documento com os campos obrigatórios presentes. A conferência dos campos que faltam vem
/// antes de qualquer leitura ou alteração da inscrição, e as demais etapas só trabalham com o pedido completo.
/// </summary>
internal sealed record PedidoDeEnvioCompleto(
    Guid ExigenciaId, string? OcorrenciaId, Guid? ApresentacaoId, string? TipoDeMidia, long TamanhoBytes)
{
    internal static FieldError ExigenciaAusente { get; } = Ausencia("exigenciaId", "Informe a exigência do documento.");

    internal static FieldError TamanhoAusente { get; } = Ausencia("tamanhoBytes", "Informe o tamanho do arquivo, em bytes.");

    /// <summary>O pedido completo, ou as recusas de cada campo obrigatório ausente, juntas.</summary>
    public static Result<PedidoDeEnvioCompleto> Conferir(PedidoDeEnvioRecebido recebido)
    {
        ArgumentNullException.ThrowIfNull(recebido);

        if (recebido is { ExigenciaId: { } exigenciaId, TamanhoBytes: { } tamanhoBytes })
        {
            return Result<PedidoDeEnvioCompleto>.Success(new PedidoDeEnvioCompleto(
                exigenciaId, recebido.OcorrenciaId, recebido.ApresentacaoId, recebido.TipoDeMidia, tamanhoBytes));
        }

        return Result<PedidoDeEnvioCompleto>.ValidationFailure([.. Ausencias(recebido)]);
    }

    private static IEnumerable<FieldError> Ausencias(PedidoDeEnvioRecebido recebido)
    {
        if (recebido.ExigenciaId is null)
        {
            yield return ExigenciaAusente;
        }

        if (recebido.TamanhoBytes is null)
        {
            yield return TamanhoAusente;
        }
    }

    private static FieldError Ausencia(string campo, string mensagem) =>
        new(campo, new DomainError(CodigosDeValidacao.Obrigatorio, mensagem));
}
