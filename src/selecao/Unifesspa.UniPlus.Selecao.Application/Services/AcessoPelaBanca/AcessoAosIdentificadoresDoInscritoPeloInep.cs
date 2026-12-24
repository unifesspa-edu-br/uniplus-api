namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Commands.NotasDoEnem;

using Kernel.Results;

using Permissoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>A decisão que a consulta do INEP exerce e se nome e CPF de quem se inscreveu podem sair.</summary>
public sealed record AcessoAosInscritosDoInep(DecisaoPermitida Exercida, bool VeIdentificadores);

public sealed class AcessoAosIdentificadoresDoInscritoPeloInep(IVerificadorDeAcesso verificador, AcessoAsInscricoesExibidas exibidas)
{
    public Task<Result<AcessoAosInscritosDoInep>> DecidirConsultaAsync(EscopoDeNotasDoEnem escopo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        return DecidirConsultaAsync(escopo, AtoAutorizadoDaBanca.DaConsultaAoInep(escopo.VersaoConfiguracaoId, escopo.Configuracao, escopo.EtapaProcessoId), cancellationToken);
    }

    internal async Task<Result<AcessoAosInscritosDoInep>> DecidirConsultaAsync(
        EscopoDeNotasDoEnem escopo, AtoAutorizadoDaBanca? ato, CancellationToken cancellationToken)
    {
        Result<ResourceContext>? consulta = ato?.Recurso(escopo.ProcessoSeletivoId, PermissaoSelecao.LotesDoRetornoDoInepConsultar.Requisito.Sensibilidade);
        if (consulta is not { IsSuccess: true }) return Result<AcessoAosInscritosDoInep>.Failure(AcessoAoProcesso.NaoEncontrado());
        DecisaoPermitida? identificador = await DecidirIdentificadorAsync(escopo, ato!, cancellationToken).ConfigureAwait(false);
        Result<DecisaoPermitida> exercida = await exibidas.DecidirAsync(identificador,
            PermissaoSelecao.LotesDoRetornoDoInepConsultar.Requisito, consulta.Value!, cancellationToken).ConfigureAwait(false);
        return exercida.IsFailure ? Result<AcessoAosInscritosDoInep>.Failure(exercida.Error!)
            : Result<AcessoAosInscritosDoInep>.Success(new(exercida.Value!, identificador is not null));
    }

    private async Task<DecisaoPermitida?> DecidirIdentificadorAsync(
        EscopoDeNotasDoEnem escopo, AtoAutorizadoDaBanca ato, CancellationToken cancellationToken)
    {
        Result<ResourceContext> recurso = ato.Recurso(escopo.ProcessoSeletivoId, PermissaoSelecao.DadosIdentificadoresConsultar.Requisito.Sensibilidade);
        if (recurso.IsFailure) return null;
        return await verificador.AvaliarAsync(PermissaoSelecao.DadosIdentificadoresConsultar.Requisito,
            recurso.Value!, cancellationToken).ConfigureAwait(false) as DecisaoPermitida;
    }

    public Task RegistrarAcessosAsync(AcessoAosInscritosDoInep acesso, IEnumerable<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acesso);
        return exibidas.RegistrarAsync(acesso.Exercida, inscricaoIds, cancellationToken);
    }
}
