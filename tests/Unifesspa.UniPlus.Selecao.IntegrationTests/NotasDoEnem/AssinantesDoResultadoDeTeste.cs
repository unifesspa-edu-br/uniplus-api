namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Collections.Concurrent;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O cadastro de assinantes de <see cref="HostComCalculoDeTeste"/>, com as duas pessoas fictícias da lista da fase do resultado. As duas
/// começam aptas a assinar pela unidade que conduz a fase, e o teste muda a situação delas.
/// </summary>
internal sealed class AssinantesDoResultadoDeTeste : IAssinanteReader
{
    internal const string ContaDeBetina = "conta-ficticia-de-betina";
    internal const string ContaDeBreno = "conta-ficticia-de-breno";
    internal const string NomeDeBetina = "Betina Fictícia dos Santos";
    internal const string NomeDeBreno = "Breno Fictício de Souza";

    /// <summary>A lista da fase do resultado.</summary>
    internal static readonly string[] Lista = [ContaDeBetina, ContaDeBreno];

    private readonly ConcurrentDictionary<string, AssinanteView> _pessoas = new(StringComparer.Ordinal)
    {
        [ContaDeBetina] = new(ContaDeBetina, NomeDeBetina, UnidadesDeTeste.Cga.OrigemId, Ativo: true, AceiteVigente: true),
        [ContaDeBreno] = new(ContaDeBreno, NomeDeBreno, UnidadesDeTeste.Cga.OrigemId, Ativo: true, AceiteVigente: true),
    };

    /// <summary>Se o servidor de identidade não responde, e então as contas não podem ser lidas.</summary>
    internal bool SemServidorDeIdentidade { get; set; }

    /// <summary>O cadastro que a API informada consulta.</summary>
    internal static AssinantesDoResultadoDeTeste De(WebApplicationFactory<HostAssemblyMarker> host) =>
        (AssinantesDoResultadoDeTeste)host.Services.GetRequiredService<IAssinanteReader>();

    internal void Inativar(string conta) => Mudar(conta, static pessoa => pessoa with { Ativo = false });

    /// <summary>A pessoa vai para uma unidade que não conduz a fase.</summary>
    internal void Transferir(string conta) => Mudar(conta, static pessoa => pessoa with { UnidadeId = UnidadesDeTeste.Ceps.OrigemId });

    public Task<IReadOnlyList<AssinanteView>> ListarAptosDasUnidadesAsync(
        IReadOnlyCollection<Guid> unidadeIds, CancellationToken cancellationToken = default) =>
        LerAsync(pessoa => pessoa is { Ativo: true, AceiteVigente: true } && unidadeIds.Contains(pessoa.UnidadeId));

    public Task<IReadOnlyList<AssinanteView>> ListarPorCodigosAsync(
        IReadOnlyCollection<string> codigos, CancellationToken cancellationToken = default) =>
        LerAsync(pessoa => codigos.Contains(pessoa.Codigo));

    private void Mudar(string conta, Func<AssinanteView, AssinanteView> mudanca) => _pessoas[conta] = mudanca(_pessoas[conta]);

    private Task<IReadOnlyList<AssinanteView>> LerAsync(Func<AssinanteView, bool> condicao) => SemServidorDeIdentidade
        ? Task.FromException<IReadOnlyList<AssinanteView>>(new EmissorDasContasIndisponivelException())
        : Task.FromResult<IReadOnlyList<AssinanteView>>([.. _pessoas.Values.Where(condicao)]);
}
