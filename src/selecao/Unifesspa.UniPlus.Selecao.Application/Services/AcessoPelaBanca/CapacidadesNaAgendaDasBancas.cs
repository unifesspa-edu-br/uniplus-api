namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Responde, sem registrar acesso, de quais bancas a pessoa pode abrir a agenda e o que ela pode fazer em cada uma.</summary>
public sealed class CapacidadesNaAgendaDasBancas(
    ResolvedorDoAtoDaAgendaDasBancas resolvedor, IVerificadorDeAcesso verificador, ICadastroDaBancaRepository cadastros)
{
    internal async Task<Result<IReadOnlyList<BancaComSessoesDto>>> ConsultarAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ContextoDaBanca>> contextos = await resolvedor.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (contextos.IsFailure) return Result<IReadOnlyList<BancaComSessoesDto>>.Failure(contextos.Error!);
        List<BancaComSessoesDto> bancas = [];
        foreach (ContextoDaBanca contexto in contextos.Value!)
        {
            Result<BancaComSessoesDto> banca = await NaBancaAsync(processoId, contexto, cancellationToken).ConfigureAwait(false);
            if (banca.IsFailure) return Result<IReadOnlyList<BancaComSessoesDto>>.Failure(banca.Error!);
            if (banca.Value is { PodeAgendar: true } or { PodeAbrirLinks: true }) bancas.Add(banca.Value!);
        }

        return Result<IReadOnlyList<BancaComSessoesDto>>.Success(await MarcarEncerradasAsync(processoId, bancas, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>A banca encerrada continua na resposta, para as sessões dela serem consultadas, sem poder agendar.</summary>
    private async Task<IReadOnlyList<BancaComSessoesDto>> MarcarEncerradasAsync(
        Guid processoId, IReadOnlyList<BancaComSessoesDto> bancas, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid> encerradas = await cadastros
            .ListarEncerradasAsync(processoId, [.. bancas.Select(static banca => banca.BancaId)], cancellationToken).ConfigureAwait(false);
        return [.. bancas.Select(banca => encerradas.Contains(banca.BancaId) ? banca with { PodeAgendar = false, Encerrada = true } : banca)];
    }

    private async Task<Result<BancaComSessoesDto>> NaBancaAsync(Guid processoId, ContextoDaBanca contexto, CancellationToken cancellationToken)
    {
        Result<bool> abrirLinks = await AlgumaPermiteAsync(
            processoId, contexto.Ato, [PermissaoSelecao.SessoesDaBancaConsultar], cancellationToken).ConfigureAwait(false);
        if (abrirLinks.IsFailure) return Result<BancaComSessoesDto>.Failure(abrirLinks.Error!);
        Result<bool> agendar = await PodeAgendarAsync(processoId, contexto.Ato, cancellationToken).ConfigureAwait(false);
        return agendar.IsSuccess
            ? Result<BancaComSessoesDto>.Success(new(contexto.Ato.Vinculos.FaseId, contexto.Ato.Vinculos.EtapaId!.Value, contexto.Ato.Vinculos.BancaId,
                contexto.Nome, agendar.Value, abrirLinks.Value, Encerrada: false))
            : Result<BancaComSessoesDto>.Failure(agendar.Error!);
    }

    /// <summary>
    /// Conduzir a banca deixa marcar. Agendar pela unidade só deixa quando a pessoa também está designada à banca ou indica a banca das pessoas
    /// convocadas, a mesma regra das rotas da agenda.
    /// </summary>
    private async Task<Result<bool>> PodeAgendarAsync(Guid processoId, AtoAutorizadoDaBanca ato, CancellationToken cancellationToken)
    {
        Result<bool> conduzir = await AlgumaPermiteAsync(
            processoId, ato, [PermissaoSelecao.SessoesDaBancaConduzir], cancellationToken).ConfigureAwait(false);
        if (conduzir.IsFailure || conduzir.Value) return conduzir;
        Result<bool> pelaUnidade = await AlgumaPermiteAsync(
            processoId, ato, [PermissaoSelecao.SessoesDaBancaAgendar], cancellationToken).ConfigureAwait(false);
        if (pelaUnidade.IsFailure || !pelaUnidade.Value) return pelaUnidade;
        foreach ((PermissionRequirement permissao, Result<ResourceContext> recurso) in AcessoAAgendaDasBancas.DesignadaOuIndica(ato, processoId))
        {
            if (recurso.IsFailure) continue;
            Result<bool> permite = Permite(await verificador.PodeAsync(permissao, recurso.Value!, cancellationToken).ConfigureAwait(false));
            if (permite.IsFailure || permite.Value) return permite;
        }

        return Result<bool>.Success(false);
    }

    /// <summary>Se alguma das permissões permite; a identidade incompleta recusa a consulta.</summary>
    private async Task<Result<bool>> AlgumaPermiteAsync(
        Guid processoId, AtoAutorizadoDaBanca ato, IReadOnlyList<PermissaoSelecao> permissoes, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await ExigenciaDeAlgumaAlternativa.PodeAsync(verificador, processoId,
            [.. permissoes.Select(permissao => new AlternativaDeAcesso(ato, permissao))], cancellationToken).ConfigureAwait(false);
        return Permite(acesso);
    }

    private static Result<bool> Permite(ResultadoDoAcesso acesso) =>
        acesso is ResultadoDoAcesso.IdentidadeIncompleta
            ? Result<bool>.Failure(AcessoAoProcesso.Recusa(acesso))
            : Result<bool>.Success(acesso is ResultadoDoAcesso.Permitido);
}
