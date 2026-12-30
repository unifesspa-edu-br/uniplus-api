namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Email;

/// <summary>Os pedidos de e-mail em memória, com o mesmo comportamento de identificador repetido e de cancelamento do registro real.</summary>
internal sealed class PedidosDeEmailEmMemoria : IRegistroDePedidosDeEmail
{
    private readonly HashSet<Guid> _registrados = [];

    internal Dictionary<Guid, EnviarEmail> Pendentes { get; } = [];

    internal List<Guid> Cancelados { get; } = [];

    internal Exception? FalhaAoRegistrar { get; set; }

    public Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> emails, CancellationToken ct)
    {
        if (FalhaAoRegistrar is { } falha) return Task.FromException<IReadOnlyList<EntregarEmail>>(falha);
        List<EntregarEmail> novos = [];
        foreach (EnviarEmail email in emails.Where(email => _registrados.Add(email.MensagemId)))
        {
            Pendentes.Add(email.MensagemId, email);
            novos.Add(new EntregarEmail(email.MensagemId, email.Finalidade));
        }

        return Task.FromResult<IReadOnlyList<EntregarEmail>>(novos);
    }

    public Task<int> CancelarNaoIniciadosAsync(IReadOnlyCollection<Guid> pedidos, CancellationToken ct)
    {
        Guid[] pendentes = [.. pedidos.Where(Pendentes.ContainsKey)];
        foreach (Guid pedido in pendentes)
        {
            Pendentes.Remove(pedido);
            Cancelados.Add(pedido);
        }

        return Task.FromResult(pendentes.Length);
    }

    public Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct) =>
        throw new NotSupportedException();
}
