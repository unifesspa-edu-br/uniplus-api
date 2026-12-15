namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Application.Abstractions.Email;

internal sealed class RegistroDeEmailsDeTeste : IRegistroDePedidosDeEmail
{
    public List<EnviarEmail> Emails { get; } = [];

    public List<Guid> Cancelados { get; } = [];

    public Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<object>>([.. mensagens.Select(Converter)]);

    private object Converter(object mensagem)
    {
        if (mensagem is not EnviarEmail email)
        {
            return mensagem;
        }

        Emails.Add(email);
        return new EntregarEmail(email.MensagemId, email.Finalidade);
    }

    public Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<int> CancelarNaoIniciadosAsync(IReadOnlyCollection<Guid> pedidos, CancellationToken ct)
    {
        Cancelados.AddRange(pedidos);
        return Task.FromResult(pedidos.Count);
    }
}
