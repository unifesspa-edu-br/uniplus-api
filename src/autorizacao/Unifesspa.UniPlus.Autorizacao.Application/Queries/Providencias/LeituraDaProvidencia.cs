namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Providencias;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Providencias;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A leitura das providências por quem administra concessões ou solicita providências: o detalhe e a fila, com a situação
/// derivada no instante da leitura e cada providência exibida registrada antes de a resposta sair (ADR-0153). Sem a
/// permissão no instante da leitura, o detalhe responde 403, a fila sai vazia, e a recusa é registrada.
/// </summary>
public sealed class LeituraDaProvidencia
{
    private readonly IProvidenciaRepository _providencias;
    private readonly TimeProvider _clock;

    public LeituraDaProvidencia(IProvidenciaRepository providencias, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(providencias);
        ArgumentNullException.ThrowIfNull(clock);

        _providencias = providencias;
        _clock = clock;
    }

    /// <param name="leitor">Quem lê, para dizer se está impedido de responder; nulo quando o token não o identifica.</param>
    internal async Task<Result<ProvidenciaDto>> ObterAsync(Guid id, IVerificadorDeAcesso verificador, Identidade? leitor, CancellationToken cancellationToken)
    {
        ProvidenciaComConcessao? item = await _providencias.ObterComConcessaoAsync(id, cancellationToken).ConfigureAwait(false);
        (DecisaoPermitida? Permitida, ResultadoDoAcesso Resultado) acesso =
            await AcessoAProvidencia.DecidirLeituraAsync(verificador, item?.Id, cancellationToken).ConfigureAwait(false);
        if (item is null || acesso.Permitida is null)
        {
            return Result<ProvidenciaDto>.Failure(Recusa(item, acesso.Resultado));
        }

        await AcessoAProvidencia.RegistrarLeituraAsync(verificador, acesso.Permitida, [item], cancellationToken).ConfigureAwait(false);
        return Result<ProvidenciaDto>.Success(ProvidenciaMapping.ToDto(item, _clock.GetUtcNow(), leitor));
    }

    internal async Task<long?> ContarPendentesAsync(IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        DecisaoPermitida? permitida = (await AcessoAProvidencia
            .AvaliarLeituraAsync(verificador, providenciaId: null, cancellationToken).ConfigureAwait(false)).Permitida;
        return permitida is null ? null : await _providencias.ContarPendentesAsync(_clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    /// <param name="leitor">Quem lê, para dizer se está impedido de responder; nulo quando o token não o identifica.</param>
    internal async Task<ListarProvidenciasResult> ListarAsync(
        ListarProvidenciasQuery query, IVerificadorDeAcesso verificador, Identidade? leitor, CancellationToken cancellationToken)
    {
        (DecisaoPermitida? Permitida, ResultadoDoAcesso Resultado) acesso =
            await AcessoAProvidencia.DecidirLeituraAsync(verificador, providenciaId: null, cancellationToken).ConfigureAwait(false);

        // A leitura negada não consulta o banco: a página sai vazia, sem continuação.
        return acesso.Permitida is null
            ? new ListarProvidenciasResult([], null, null)
            : await EntregarPaginaAsync(query, verificador, acesso.Permitida, leitor, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ListarProvidenciasResult> EntregarPaginaAsync(
        ListarProvidenciasQuery query, IVerificadorDeAcesso verificador, DecisaoPermitida permitida, Identidade? leitor,
        CancellationToken cancellationToken)
    {
        DateTimeOffset agora = _clock.GetUtcNow();
        FiltroDeProvidencias filtro = new(agora, query.Situacao, query.ConcessaoId);
        (IReadOnlyList<ProvidenciaComConcessao> itens, (string, Guid)? anterior, (string, Guid)? proximo) = await _providencias
            .ListarPaginadoAsync(filtro, query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken)
            .ConfigureAwait(false);
        await AcessoAProvidencia.RegistrarLeituraAsync(verificador, permitida, itens, cancellationToken).ConfigureAwait(false);

        return itens.Count == 0
            ? new ListarProvidenciasResult([], null, null)
            : new ListarProvidenciasResult([.. itens.Select(i => ProvidenciaMapping.ToResumo(i, agora, leitor))], anterior, proximo);
    }

    private static DomainError Recusa(ProvidenciaComConcessao? item, ResultadoDoAcesso resultado) =>
        (resultado, item) switch
        {
            (ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, _) => ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente,
            (_, null) => ProvidenciaHandlerErros.NaoEncontrada(),
            _ => ProvidenciaHandlerErros.SemPermissao(),
        };
}
