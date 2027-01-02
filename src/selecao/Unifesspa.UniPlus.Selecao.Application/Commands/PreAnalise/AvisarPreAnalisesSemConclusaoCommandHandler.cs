namespace Unifesspa.UniPlus.Selecao.Application.Commands.PreAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

/// <summary>Registra os pedidos de e-mail do momento. O que já foi pedido não se repete: o identificador é o mesmo.</summary>
public static class AvisarPreAnalisesSemConclusaoCommandHandler
{
    /// <returns>Quantos pedidos novos, com as entregas deles.</returns>
    public static async Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> Handle(
        AvisarPreAnalisesSemConclusaoCommand command, AvisoDePreAnaliseSemConclusao aviso,
        IRegistroDePedidosDeEmail registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(aviso);
        ArgumentNullException.ThrowIfNull(registro);
        IReadOnlyList<EnviarEmail> emails = await aviso.MontarAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<EntregarEmail> entregas =
            emails.Count == 0 ? [] : await registro.RegistrarAsync(emails, cancellationToken).ConfigureAwait(false);
        return (Result<int>.Success(entregas.Count), entregas);
    }
}
