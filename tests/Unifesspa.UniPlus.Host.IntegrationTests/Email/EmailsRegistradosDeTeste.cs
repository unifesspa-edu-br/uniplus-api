namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Collections.Concurrent;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

internal sealed class EmailsRegistradosDeTeste
{
    private readonly ConcurrentDictionary<Guid, EnviarEmail> _emails = new();

    public EnviarEmail Do(EntregarEmail referencia) => _emails[referencia.Referencia];

    public void Guardar(IEnumerable<EnviarEmail> emails, IEnumerable<EntregarEmail> referencias)
    {
        Dictionary<Guid, EnviarEmail> porId = emails.DistinctBy(e => e.MensagemId).ToDictionary(e => e.MensagemId);
        foreach (EntregarEmail referencia in referencias)
        {
            if (porId.TryGetValue(referencia.Referencia, out EnviarEmail? email))
                _emails[referencia.Referencia] = email;
        }
    }
}

internal sealed class RegistroDeEmailsDeTeste(IRegistroDePedidosDeEmail original, EmailsRegistradosDeTeste emails, CatalogoDeFinalidadesDeEmail catalogo) : IRegistroDePedidosDeEmail
{
    public async Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> entrada, CancellationToken ct)
    {
        ConferirFinalidades(entrada);
        IReadOnlyList<EntregarEmail> saida = await original.RegistrarAsync(entrada, ct);
        emails.Guardar(entrada, saida);
        return saida;
    }

    public async Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct)
    {
        List<object> entrada = mensagens.ToList();
        ConferirFinalidades(entrada.OfType<EnviarEmail>());
        IReadOnlyList<object> saida = await original.ConverterAsync(entrada, ct);
        emails.Guardar(entrada.OfType<EnviarEmail>(), saida.OfType<EntregarEmail>());
        return saida;
    }

    private void ConferirFinalidades(IEnumerable<EnviarEmail> entrada)
    {
        int desconhecidas = entrada.Count(email => !catalogo.Reconhece(email.Finalidade));
        Assert.True(desconhecidas == 0, $"Finalidades de e-mail não reconhecidas: {desconhecidas}.");
    }

}
