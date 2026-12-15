namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using Unifesspa.UniPlus.Application.Abstractions.Email;

internal sealed class RegistroDeEmailDeTeste : IRegistroDePedidosDeEmail
{
    public List<EnviarEmail> Emails { get; } = [];

    public Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct)
    {
        Emails.AddRange(emails);
        return Task.FromResult<IReadOnlyList<EntregarEmail>>(emails.Select(static e => new EntregarEmail(e.MensagemId, e.Finalidade)).ToList());
    }

    public async Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct)
    {
        List<object> entrada = mensagens.ToList();
        IReadOnlyList<EntregarEmail> referencias = await RegistrarAsync(entrada.OfType<EnviarEmail>().ToList(), ct);
        Dictionary<Guid, EntregarEmail> porId = referencias.ToDictionary(static e => e.Referencia);
        return entrada.Select(m => m is EnviarEmail email ? porId[email.MensagemId] : m).ToList();
    }

    public Task<int> CancelarNaoIniciadosAsync(IReadOnlyCollection<Guid> pedidos, CancellationToken ct) => throw new NotSupportedException();
}
