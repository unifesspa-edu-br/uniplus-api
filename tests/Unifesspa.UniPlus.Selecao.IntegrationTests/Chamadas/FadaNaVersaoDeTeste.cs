namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Faz a versão lida do edital citar o dado que decide quem recebe o FADA, sem publicar um edital com o acréscimo. O resto
/// vem da leitura de produção, e sem dado informado nada muda.
/// </summary>
internal sealed class FadaNaVersaoDeTeste
{
    public string? Dado { get; set; }

    public ServiceDescriptor SobreALeituraDeProducao(IServiceCollection servicos)
    {
        Type producao = servicos.Single(servico => servico.ServiceType == typeof(IFaseNaVersaoVigente)).ImplementationType!;
        return ServiceDescriptor.Scoped<IFaseNaVersaoVigente>(provedor =>
            new Leitura((IFaseNaVersaoVigente)ActivatorUtilities.CreateInstance(provedor, producao), this));
    }

    private sealed class Leitura(IFaseNaVersaoVigente producao, FadaNaVersaoDeTeste fada) : IFaseNaVersaoVigente
    {
        public Task TravarProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
            producao.TravarProcessoAsync(processoSeletivoId, cancellationToken);

        public Task TravarProcessoComExclusividadeAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
            producao.TravarProcessoComExclusividadeAsync(processoSeletivoId, cancellationToken);

        public async Task<Result<FaseNaVersaoVigente>> LerAsync(
            Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken = default)
        {
            Result<FaseNaVersaoVigente> lida = await producao.LerAsync(processoSeletivoId, faseId, instante, cancellationToken);
            return lida.IsFailure || fada.Dado is null
                ? lida
                : Result<FaseNaVersaoVigente>.Success(lida.Value! with { DadoDeElegibilidadeDoFada = fada.Dado });
        }

        public Task<Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>> FormulariosSemPrazoDeEnvioAsync(
            Guid processoSeletivoId, Guid faseId, DateTimeOffset publicacao, DateTimeOffset inicioDoEnvio, DateTimeOffset fimDoEnvio,
            CancellationToken cancellationToken = default) =>
            producao.FormulariosSemPrazoDeEnvioAsync(
                processoSeletivoId, faseId, publicacao, inicioDoEnvio, fimDoEnvio, cancellationToken);

        public Task<Result<long>> PessoasDaReservaAsync(
            Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, int numeroDaChamada, int vagas,
            CancellationToken cancellationToken = default) =>
            producao.PessoasDaReservaAsync(processoSeletivoId, faseId, instante, numeroDaChamada, vagas, cancellationToken);
    }
}
