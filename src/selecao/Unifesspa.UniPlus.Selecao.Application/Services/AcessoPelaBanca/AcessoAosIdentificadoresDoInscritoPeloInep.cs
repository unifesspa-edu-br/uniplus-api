namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Commands.NotasDoEnem;

using Kernel.Results;

using Permissoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

public sealed class AcessoAosIdentificadoresDoInscritoPeloInep(IVerificadorDeAcesso verificador)
{
    public Task<DecisaoPermitida?> DecidirIdentificadorAsync(EscopoDeNotasDoEnem escopo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        return DecidirIdentificadorAsync(escopo, AtoAutorizadoDaBanca.DaConsultaAoInep(escopo.VersaoConfiguracaoId, escopo.Configuracao, escopo.EtapaProcessoId), cancellationToken);
    }

    internal async Task<DecisaoPermitida?> DecidirIdentificadorAsync(EscopoDeNotasDoEnem escopo, AtoAutorizadoDaBanca? ato, CancellationToken cancellationToken)
    {
        if (ato is null) return null;
        Result<ResourceContext> recurso = ato.Recurso(escopo.ProcessoSeletivoId, PermissaoSelecao.DadosIdentificadoresConsultar.Requisito.Sensibilidade);
        if (recurso.IsFailure) return null;
        return await verificador.AvaliarAsync(PermissaoSelecao.DadosIdentificadoresConsultar.Requisito,
            recurso.Value!, cancellationToken).ConfigureAwait(false) as DecisaoPermitida;
    }

    public Task RegistrarAcessosAsync(DecisaoPermitida decisao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken) =>
        verificador.RegistrarParaCadaAsync(decisao, ResourceTiposSelecao.Inscricao,
            [.. inscricaoIds.Distinct()], resourceEhInscricao: true, cancellationToken);
}
