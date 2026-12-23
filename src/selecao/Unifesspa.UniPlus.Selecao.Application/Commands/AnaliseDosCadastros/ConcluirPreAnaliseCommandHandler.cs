namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

public static class ConcluirPreAnaliseCommandHandler
{
    public static async Task<Result<PreAnaliseConcluidaDto>> Handle(ConcluirPreAnaliseCommand command,
        LeituraDoCadastroAntesDasTravas leitura, ConclusaoDaPreAnaliseDoCadastro conclusao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(conclusao);
        Result<CadastroLidoAntesDasTravas> lido = await leitura.LerAsync(command.AtoAutorizado, command.ProcessoSeletivoId,
            command.AvaliacaoId, BancaEmQueSeAssumeCadastro.Buscar, cancellationToken).ConfigureAwait(false);
        return lido.IsFailure
            ? Result<PreAnaliseConcluidaDto>.ValidationFailure(lido.Errors)
            : await conclusao.ConcluirAsync(command, lido.Value!, cancellationToken).ConfigureAwait(false);
    }
}
