namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Commands.DocumentosDaInscricao;

using Kernel.Results;

/// <summary>
/// O pedido de envio de documento com os campos obrigatórios presentes. A conferência dos campos que faltam vem
/// antes de qualquer leitura ou alteração da inscrição, e as demais etapas só trabalham com o pedido completo.
/// </summary>
internal sealed record PedidoDeEnvioCompleto(
    Guid ProcessoSeletivoId, Guid ExigenciaId, string? OcorrenciaId, Guid? ApresentacaoId, string? TipoDeMidia, long TamanhoBytes)
{
    /// <summary>O pedido completo, ou as recusas de cada campo obrigatório ausente, juntas.</summary>
    public static Result<PedidoDeEnvioCompleto> Conferir(IniciarEnvioDeDocumentoDaInscricaoCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command is { ExigenciaId: { } exigenciaId, TamanhoBytes: { } tamanhoBytes })
        {
            return Result<PedidoDeEnvioCompleto>.Success(new PedidoDeEnvioCompleto(
                command.ProcessoSeletivoId, exigenciaId, command.OcorrenciaId, command.ApresentacaoId, command.TipoDeMidia, tamanhoBytes));
        }

        return Result<PedidoDeEnvioCompleto>.ValidationFailure([.. Ausencias(command)]);
    }

    private static IEnumerable<FieldError> Ausencias(IniciarEnvioDeDocumentoDaInscricaoCommand command)
    {
        if (command.ExigenciaId is null)
        {
            yield return Ausencia("exigenciaId", "Informe a exigência do documento.");
        }

        if (command.TamanhoBytes is null)
        {
            yield return Ausencia("tamanhoBytes", "Informe o tamanho do arquivo, em bytes.");
        }
    }

    private static FieldError Ausencia(string campo, string mensagem) =>
        new(campo, new DomainError(CodigosDeValidacao.Obrigatorio, mensagem));
}
