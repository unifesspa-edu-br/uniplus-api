namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Perfis;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.RevisoesDasConcessoes;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Handler da proposta de versão; o caso de uso vive em <see cref="PropostasDeVersao"/>.</summary>
public static class CriarVersaoDoPerfilCommandHandler
{
    public static async Task Before(CriarVersaoDoPerfilCommand command, MaterializacaoPrevia previa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(previa);

        await previa.GarantirAsync(command.PerfilId, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<(Result<ResultadoDaPropostaDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        CriarVersaoDoPerfilCommand command, PropostasDeVersao propostas, IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(propostas);

        GravacaoDaOperacao<ResultadoDaPropostaDto> gravacao = await propostas
            .ProporAsync(command.PerfilId, command.Dados, cancellationToken)
            .ConfigureAwait(false);

        return (gravacao.Resultado, await registro.ConverterAsync(gravacao.Avisos, cancellationToken).ConfigureAwait(false));
    }
}
