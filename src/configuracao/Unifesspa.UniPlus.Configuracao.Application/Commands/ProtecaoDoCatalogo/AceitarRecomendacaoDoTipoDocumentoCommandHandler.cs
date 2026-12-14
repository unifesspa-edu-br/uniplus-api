namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Abstractions;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AceitarRecomendacaoDoTipoDocumentoCommandHandler
{
    public static async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(
        AceitarRecomendacaoDoTipoDocumentoCommand command,
        AceiteDaRecomendacaoDoTipo aceite,
        IUserContext userContext,
        IRegistroDePedidosDeEmail registro,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(aceite);
        (Result resposta, IEnumerable<object> mensagens) = await aceite.AplicarAsync(command, userContext, cancellationToken).ConfigureAwait(false);
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }
}

public sealed class AceiteDaRecomendacaoDoTipo(
    ITipoDocumentoRepository tipos,
    IAtoDaProtecaoDoCatalogoRepository atos,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<(Result Resposta, IEnumerable<object> Mensagens)> AplicarAsync(
        AceitarRecomendacaoDoTipoDocumentoCommand command, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(userContext);
        var transicao = new TransicaoDoTipo(atos, AtorDoToken.De(userContext), timeProvider.GetUtcNow());
        Result resultado = await MutacaoDoTipo.AplicarAsync(
            command.Id, transicao.Aceitar, tipos, unitOfWork, Conflito(), cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure || transicao.Aceito is not { } aceito
            ? (resultado, [])
            : (resultado, AvisosDaProtecaoDoCatalogo.DoAceite(
                command.Destinatarios, "tipo de documento", aceito.Nome, aceito.Codigo.Valor, aceito.ClassificacaoProtecao));
    }

    private static DomainError Conflito() => new(
        ProtecaoDoCatalogoErrorCodes.ConflitoDeConcorrencia,
        "O tipo de documento foi alterado concorrentemente; confira a proteção e tente de novo.");

    private sealed class TransicaoDoTipo(IAtoDaProtecaoDoCatalogoRepository atos, AtorDoAto ator, DateTimeOffset agora)
    {
        public TipoDocumento? Aceito { get; private set; }

        public Result Aceitar(TipoDocumento tipo)
        {
            Result resultado = tipo.AceitarRecomendacaoDaProtecao(ator.ContaId, agora);
            if (resultado.IsSuccess)
            {
                Aceito = tipo;
                atos.Registrar(tipo, AtoDaProtecao.Aceite, ator, agora);
            }

            return resultado;
        }
    }
}
