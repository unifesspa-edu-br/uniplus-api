namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Confirma o envio e devolve o pedido de verificação, que sai na mesma transação do arquivo.</summary>
public static class ConfirmarEnvioDeDocumentoDoRecursoCommandHandler
{
    public static async Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ConfirmarEnvioDeDocumentoDoRecursoCommand command, IProcessoSeletivoRepository processos, ConfirmacaoDoEnvioNoRecurso confirmacao,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(confirmacao);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<ArquivoLidoDoRecurso> confirmado = await confirmacao.ConfirmarAsync(command, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = await GravacaoDosDocumentosDoRecurso
            .GravarAsync(confirmado.Errors, unitOfWork, cancellationToken).ConfigureAwait(false);

        return recusas.Count > 0
            ? (Result<ArquivoDaApresentacaoDto>.ValidationFailure(recusas), [])
            : (Result<ArquivoDaApresentacaoDto>.Success(Projetar(confirmado.Value!)), [PedidoDeVerificacao.De(confirmado.Value!.Arquivo)]);
    }

    // O prazo está aberto e o arquivo não consta de versão: a pessoa pode retirá-lo.
    private static ArquivoDaApresentacaoDto Projetar(ArquivoLidoDoRecurso confirmado)
    {
        ApresentacaoDeDocumento documento = confirmado.DoRecurso.DocumentoDe(confirmado.Arquivo)
            ?? throw new InvalidOperationException($"O arquivo {confirmado.Arquivo.Id} do recurso não tem documento.");

        return ArquivoDaApresentacaoDto.De(
            confirmado.Arquivo, documento, confirmado.DoRecurso.RotuloDe(confirmado.Arquivo), retiradoNaCorrecaoPendente: false, podeRemover: true);
    }
}
