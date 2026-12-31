namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// Decide se quem consulta a conta, na consulta ou na inclusão, pode incluir pessoa na portaria, sobre a portaria. Quem não designa em
/// nenhuma análise do processo recebe não encontrado; portaria que não existe, ou só de outra unidade, recebe não encontrada. A recusa é
/// registrada uma só vez, com a busca não executada; a decisão permitida segue para o registro da consulta.
/// </summary>
public sealed class AcessoDaConsultaPorPortaria(
    AcessoAsPortarias acesso,
    IPortariaDeDesignacaoRepository portarias,
    IVerificadorDeAcesso verificador,
    IRegistroDaConsultaDeConta registro)
{
    internal async Task<Result<DecisaoPermitida>> DecidirParaPessoaAsync(Guid processoId, PessoaAberta pessoa, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(PermissaoSelecao.BancasDesignar.Requisito,
            Resource(processoId, pessoa.Portaria.Id, pessoa.Analise), cancellationToken).ConfigureAwait(false);
        if (decisao is DecisaoPermitida { Registro.ResourceId: not null } permitida)
        {
            return Result<DecisaoPermitida>.Success(permitida);
        }

        Result<PortariaConsultada> recusa = await RecusarAsync(decisao, true, cancellationToken).ConfigureAwait(false);
        return Result<DecisaoPermitida>.Failure(recusa.Error!);
    }

    internal async Task<Result<PortariaConsultada>> DecidirAsync(Guid processoId, Guid portariaId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AnaliseDoProcesso>> analises = await acesso.LerAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (analises.IsFailure)
        {
            return Result<PortariaConsultada>.Failure(analises.Error!);
        }

        return await DecidirNasAnalisesAsync((processoId, portariaId), analises.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PortariaConsultada>> DecidirNasAnalisesAsync(
        (Guid ProcessoId, Guid PortariaId) rota, IReadOnlyList<AnaliseDoProcesso> analises, CancellationToken cancellationToken)
    {
        (Guid processoId, Guid portariaId) = rota;
        HashSet<Guid> permitidas = await acesso
            .PermitidasAsync(processoId, analises, PermissaoSelecao.BancasDesignar, cancellationToken).ConfigureAwait(false);
        PortariaDeDesignacao? portaria = await AlcancadaAsync(rota, permitidas, cancellationToken).ConfigureAwait(false);
        AnaliseDoProcesso? analise = portaria is null ? null : new AnalisesComAcesso(analises, permitidas).PelaQualAlcanca(portaria);

        DecisaoDeAcesso decisao = await verificador
            .AvaliarAsync(PermissaoSelecao.BancasDesignar.Requisito, Resource(processoId, portariaId, analise), cancellationToken)
            .ConfigureAwait(false);

        return analise is not null && decisao is DecisaoPermitida { Registro.ResourceId: not null } permitida
            ? Result<PortariaConsultada>.Success(new(portaria!, analises, analise.AnaliseId, permitida))
            : await RecusarAsync(decisao, permitidas.Count > 0, cancellationToken).ConfigureAwait(false);
    }

    // Nenhuma pessoa vem com a portaria: quem já consta nela é lido por conta.
    private async Task<PortariaDeDesignacao?> AlcancadaAsync(
        (Guid ProcessoId, Guid PortariaId) rota, IReadOnlySet<Guid> permitidas, CancellationToken cancellationToken) =>
        await acesso.AlcancaAsync(rota.ProcessoId, rota.PortariaId, permitidas, cancellationToken).ConfigureAwait(false)
            ? await portarias.ObterComPessoasDasAnalisesAsync(rota.ProcessoId, rota.PortariaId, [], cancellationToken)
                .ConfigureAwait(false)
            : null;

    private static ResourceContext? Resource(Guid processoId, Guid portariaId, AnaliseDoProcesso? analise)
    {
        Result<ResourceContext> resource = AcessoAoProcesso.PortariaDaConsulta(processoId, portariaId, analise?.Unidade?.UnidadeId);
        return resource.IsSuccess ? resource.Value : null;
    }

    private async Task<Result<PortariaConsultada>> RecusarAsync(DecisaoDeAcesso decisao, bool designaNoProcesso, CancellationToken cancellationToken)
    {
        if (RegistroDe(decisao) is { } registroDaDecisao)
        {
            await registro.RegistrarFinalAsync(registroDaDecisao, SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, cancellationToken)
                .ConfigureAwait(false);
        }

        return Result<PortariaConsultada>.Failure(
            designaNoProcesso ? PortariaErrors.NaoEncontrada() : AcessoAoProcesso.RecusaOuNaoEncontrado(decisao.Resultado, AcessoAoProcesso.NaoEncontrado()));
    }

    // Sem sujeito não há decisão a registrar: a recusa é de autenticação.
    private static RegistroDecisaoAcesso? RegistroDe(DecisaoDeAcesso decisao) => decisao switch
    {
        DecisaoPermitida permitida => permitida.Registro,
        DecisaoNegada negada => negada.Registro,
        _ => null,
    };
}

internal sealed record PortariaConsultada(
    PortariaDeDesignacao Portaria, IReadOnlyList<AnaliseDoProcesso> Analises, Guid AnaliseId, DecisaoPermitida Decisao);
