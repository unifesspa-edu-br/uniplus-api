namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Instalacoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Instalacoes;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler da trilha da instalação: os eventos são montados na leitura, sem tabela de eventos. A permissão é decidida de
/// novo antes de a resposta sair: sem ela, nenhum evento é entregue e a recusa é registrada; com ela, a instalação lida
/// entra na trilha de acesso (ADR-0153).
/// </summary>
public static class ObterTrilhaDaInstalacaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<EventoDaTrilhaDto>>> Handle(
        ObterTrilhaDaInstalacaoQuery query,
        IEnumerable<IEventosDaOrigem> origens,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        Validar(query, origens, verificador);
        IReadOnlyList<EventoDaTrilhaDto>? trilha = await origens.Single(o => o.Tipo == TipoDeOrigem.Instalacao).ObterAsync(query.Id, cancellationToken).ConfigureAwait(false);
        (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso = await AcessoAConcessao.DecidirAsync(
            verificador, trilha is null ? null : query.Id, cancellationToken, ResourceTiposAutorizacao.Instalacao).ConfigureAwait(false);
        if (trilha is null || acesso.Permitida is null)
        {
            return Result<IReadOnlyList<EventoDaTrilhaDto>>.Failure(Recusa(acesso.Resultado));
        }

        await verificador.RegistrarParaCadaAsync(
            acesso.Permitida, ResourceTiposAutorizacao.Instalacao, [query.Id], cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<EventoDaTrilhaDto>>.Success(trilha);
    }

    private static DomainError Recusa(ResultadoDoAcesso resultado) =>
        resultado == ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente
            ? ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente : InstalacaoHandlerErros.NaoEncontrada();

    private static void Validar(ObterTrilhaDaInstalacaoQuery query, IEnumerable<IEventosDaOrigem> origens, IVerificadorDeAcesso verificador)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(origens);
        ArgumentNullException.ThrowIfNull(verificador);
    }
}
