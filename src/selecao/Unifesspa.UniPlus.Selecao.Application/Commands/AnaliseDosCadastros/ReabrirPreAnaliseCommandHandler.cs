namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

public static class ReabrirPreAnaliseCommandHandler
{
    public static async Task<Result<PreAnaliseReabertaDto>> Handle(ReabrirPreAnaliseCommand command,
        LeituraDoCadastroAntesDasTravas leitura, ReaberturaDaPreAnaliseDoCadastro reabertura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(reabertura);

        Result<CadastroLidoAntesDasTravas> lido = await leitura.LerAsync(command.AtoAutorizado, command.ProcessoSeletivoId,
            command.AvaliacaoId, BancaEmQueSeAssumeCadastro.Buscar, cancellationToken).ConfigureAwait(false);
        return lido.IsFailure
            ? Result<PreAnaliseReabertaDto>.ValidationFailure(lido.Errors)
            : await reabertura.ReabrirAsync(command, lido.Value!, cancellationToken).ConfigureAwait(false);
    }
}
