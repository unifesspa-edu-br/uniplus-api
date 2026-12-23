namespace Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Authorization.Projecao;

/// <summary>
/// Confere, quando a aplicação sobe, que o DTO administrativo de cada módulo não classifica uma propriedade lida direto da
/// coluna abaixo da classificação do modelo, e que o valor derivado declara a transformação (ADR-0153). Construir o
/// modelo não conecta ao banco. A violação aborta a subida: a aplicação não serve uma resposta que classifica o dado
/// abaixo de onde ele está guardado.
/// </summary>
internal sealed class ConferenciaDoDtoAdministrativoNaSubida(
    IServiceScopeFactory escopos, IEnumerable<AssemblyComDtoAdministrativo> assemblies) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ExigirDtoConforme();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private void ExigirDtoConforme()
    {
        using IServiceScope escopo = escopos.CreateScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        IReadOnlyList<string> violacoes = ConferenciaDoDtoClassificado.Conferir(
            assemblies.Select(static item => item.Assembly).Distinct().SelectMany(static assembly => assembly.GetExportedTypes()),
            ConferenciaDaClassificacaoDoModelo.Classificacoes(contexto.Model));

        if (violacoes.Count > 0)
        {
            throw new InvalidOperationException(
                "Há DTO administrativo que classifica o dado abaixo do modelo: " + string.Join(" ", violacoes));
        }
    }
}
