namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class IniciarAssinadoDaListaCommandHandler
{
    public static async Task<Result<IniciarEnvioDoAssinadoDto>> Handle(
        IniciarAssinadoDaListaCommand command, AssinadoDaListaDaChamada lista, ConferenciaDoAssinadoDaChamada conferencia, EnvioDaListaAssinada envio,
        IProcessoSeletivoRepository processos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(lista);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(envio);
        ArgumentNullException.ThrowIfNull(processos);
        await processos.TravarParaCalcularAClassificacaoAsync(command.Lista.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<(ChamadaLocalizada Chamada, PdfParaAssinar Pdf)> lido = await lista
            .LocalizarAsync(command.Lista, command.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<IniciarEnvioDoAssinadoDto>.Failure(lido.Error!);
        DomainError? recusa = await conferencia.RecusaAsync(lido.Value.Chamada, lido.Value.Pdf, cancellationToken).ConfigureAwait(false);
        return recusa is null
            ? await envio.IniciarAsync(lido.Value.Pdf.Gerado, cancellationToken).ConfigureAwait(false)
            : Result<IniciarEnvioDoAssinadoDto>.Failure(recusa);
    }
}
