namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

/// <summary>O cliente HTTP das APIs da agenda e das salas do Google, cujo endereço não sai no rastro.</summary>
internal static class ClienteHttpDoGoogle
{
    internal static readonly TimeSpan Prazo = TimeSpan.FromSeconds(10);

    public static void Registrar(IServiceCollection services, string nome, Uri enderecoBase) =>
        services.AddHttpClient(nome, cliente =>
            {
                cliente.BaseAddress = enderecoBase;
                cliente.Timeout = Prazo;
                cliente.MaxResponseContentBufferSize = 256 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(static servicos => AcessoAoGoogleRegistration.CriarManipulador(servicos, new PropagadorSemEnvio()))
            .ComRastreamentoSemEndereco();
}
