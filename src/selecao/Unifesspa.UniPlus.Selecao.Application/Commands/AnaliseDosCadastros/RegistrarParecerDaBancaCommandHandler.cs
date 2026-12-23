namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;



using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AcessoPelaBanca;
using Services.AnaliseDosCadastros;

/// <summary>
/// Lê o cadastro e os documentos antes de travar qualquer linha, porque a leitura decifra e consulta permissões; a conclusão prepara o
/// parecer, trava, confere o estado e grava.
/// </summary>
public static class RegistrarParecerDaBancaCommandHandler
{
    public static async Task<Result<ParecerRegistradoDto>> Handle(RegistrarParecerDaBancaCommand command,
        LeituraDoCadastroAntesDasTravas leitura, ConclusaoDoParecer conclusao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(conclusao);
        Result<CadastroLidoAntesDasTravas> lido = await leitura.LerAsync(
            command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, BancaQueAnalisaCadastros.QueDistribui, cancellationToken).ConfigureAwait(false);
        return lido.IsFailure
            ? Result<ParecerRegistradoDto>.ValidationFailure(lido.Errors)
            : await conclusao.ConcluirAsync(command, lido.Value!, cancellationToken).ConfigureAwait(false);
    }
}
