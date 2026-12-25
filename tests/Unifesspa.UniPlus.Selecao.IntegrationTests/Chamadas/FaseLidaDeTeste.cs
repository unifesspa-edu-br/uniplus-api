namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Muda o que a versão lida do edital diz da fase, sem publicar um edital com o acréscimo do FADA ou com documento que dependa
/// do vínculo. O resto vem da leitura de produção, e sem nada informado nada muda.
/// </summary>
internal sealed class FaseLidaDeTeste
{
    /// <summary>O dado que decide quem recebe o FADA.</summary>
    public string? DadoDoFada { get; set; }

    /// <summary>Se algum documento da fase depende do vínculo ativo de graduação.</summary>
    public bool DependeDoVinculo { get; set; }

    public ServiceDescriptor SobreALeituraDeProducao(IServiceCollection servicos)
    {
        Type producao = servicos.Single(servico => servico.ServiceType == typeof(IFaseNaVersaoVigente)).ImplementationType!;
        return ServiceDescriptor.Scoped<IFaseNaVersaoVigente>(provedor =>
            new Leitura((IFaseNaVersaoVigente)ActivatorUtilities.CreateInstance(provedor, producao), this));
    }

    private sealed class Leitura(IFaseNaVersaoVigente producao, FaseLidaDeTeste mudancas) : IFaseNaVersaoVigente
    {
        public Task TravarProcessoComExclusividadeAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
            producao.TravarProcessoComExclusividadeAsync(processoSeletivoId, cancellationToken);

        public async Task<Result<FaseNaVersaoVigente>> LerAsync(
            Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken = default)
        {
            Result<FaseNaVersaoVigente> lida = await producao.LerAsync(processoSeletivoId, faseId, instante, cancellationToken);
            return lida.IsFailure
                ? lida
                : Result<FaseNaVersaoVigente>.Success(lida.Value! with
                {
                    DadoDeElegibilidadeDoFada = mudancas.DadoDoFada ?? lida.Value.DadoDeElegibilidadeDoFada,
                    AlgumDocumentoDependeDoVinculo = mudancas.DependeDoVinculo || lida.Value.AlgumDocumentoDependeDoVinculo,
                });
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
