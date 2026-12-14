namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Application.Abstractions;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class AceitarRecomendacaoDoDadoCandidatoCommandHandler
{
    public static async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(
        AceitarRecomendacaoDoDadoCandidatoCommand command,
        AlteracaoConferidaDoDado alteracoes,
        IAtoDaProtecaoDoCatalogoRepository atos,
        IUserContext userContext,
        TimeProvider timeProvider,
        IRegistroDePedidosDeEmail registro,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(timeProvider);

        (Result resposta, IEnumerable<object> mensagens) = await new AceiteDaRecomendacao(atos, AtorDoToken.De(userContext), timeProvider.GetUtcNow())
            .AplicarAsync(command, alteracoes, cancellationToken).ConfigureAwait(false);
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }
}
