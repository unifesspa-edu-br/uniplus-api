namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Transfere o cadastro para outra unidade. A permissão é a da unidade de origem, que o filtro da rota decidiu; o
/// destino só precisa estar ativo. A pessoa ativa recebe novo convite, mesmo que o aceite anterior estivesse vigente.
/// </summary>
public static class TransferirAssinanteCommandHandler
{
    public static Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        TransferirAssinanteCommand command,
        IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return AcaoSobreAssinante.ExecutarAsync(
            repositorio, command.UnidadeId, command.Id, command.VersaoEsperada,
            pessoa => TransferirAsync(pessoa, command, repositorio, convite, unitOfWork, cancellationToken), cancellationToken);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> TransferirAsync(
        PessoaCadastradaParaAssinar pessoa, TransferirAssinanteCommand command, IRepositorioDosAssinantes repositorio,
        ConviteDeAceiteDoAssinante convite, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<UnidadeView> destino = await convite.UnidadeAtivaAsync(command.UnidadeDeDestinoId, "unidadeDeDestinoId", cancellationToken).ConfigureAwait(false);
        return destino.Value is not { } unidadeAtiva
            ? AcaoSobreAssinante.Recusada(destino.Errors)
            : await AplicarAsync(pessoa, unidadeAtiva, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinanteDto>, IEnumerable<object>)> AplicarAsync(
        PessoaCadastradaParaAssinar pessoa, UnidadeView destino, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result transferencia = pessoa.Transferir(destino.Id);
        if (transferencia.IsFailure)
        {
            return AcaoSobreAssinante.Recusada(transferencia.Errors);
        }

        EnviarEmail? aviso = pessoa.Ativa ? await convite.PrepararAsync(pessoa, destino, cancellationToken).ConfigureAwait(false) : null;
        return await AcaoSobreAssinante.ConcluirAsync(pessoa, aviso, repositorio, convite, unitOfWork, cancellationToken).ConfigureAwait(false);
    }
}
