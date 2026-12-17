namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Decide se quem consulta a conta pode designar na banca do endereço: confere o lugar da banca na versão publicada
/// vigente e a permissão de designar na unidade da fase, que vale para qualquer banca dessa unidade. Fase, etapa ou banca
/// que não se resolve, endereço divergente e permissão só em outra unidade recebem a mesma recusa de banca não encontrada.
/// A recusa é registrada uma só vez, com a busca não executada; a decisão permitida segue para o registro da consulta.
/// </summary>
public sealed class AcessoDaConsultaDeConta(
    IVerificadorDeAcesso verificador,
    IUnidadeDaFaseNaVersaoVigente fases,
    LeituraDaDesignacao leitura,
    IRegistroDaConsultaDeConta registro)
{
    public async Task<Result<DecisaoPermitida>> DecidirAsync(ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        UnidadeDaFase? fase = await FaseDaBancaAsync(consulta, cancellationToken).ConfigureAwait(false);
        ResourceContext? resource = ResourceDaBanca(fase, consulta);
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(PermissaoSelecao.BancasDesignar.Requisito, resource, cancellationToken)
            .ConfigureAwait(false);

        return decisao is DecisaoPermitida { Registro.ResourceId: not null } permitida
            ? Result<DecisaoPermitida>.Success(permitida)
            : await RecusarAsync(decisao, consulta, cancellationToken).ConfigureAwait(false);
    }

    // A banca só vale no lugar em que a versão publicada a declara: a fase ou a etapa do endereço.
    private async Task<UnidadeDaFase?> FaseDaBancaAsync(ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        Result<BancasPublicadas?> publicadas = await leitura.BancasPublicadasAsync(consulta.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (publicadas.Value?.Da(consulta.BancaId) is not { } banca || banca.FaseId != consulta.FaseId || banca.EtapaId != consulta.EtapaId)
        {
            return null;
        }

        UnidadeDaFase? fase = consulta.EtapaId is Guid etapa
            ? await fases.DaEtapaAsync(consulta.ProcessoId, etapa, cancellationToken).ConfigureAwait(false)
            : await fases.DaFaseAsync(consulta.ProcessoId, consulta.FaseId, cancellationToken).ConfigureAwait(false);

        return fase?.FaseId == consulta.FaseId ? fase : null;
    }

    // Sem o lugar resolvido o resource não leva unidade nem banca, e o ponto de decisão o nega por falta do escopo.
    private static ResourceContext? ResourceDaBanca(UnidadeDaFase? fase, ConsultarContaParaDesignacaoQuery consulta) =>
        fase is not null && AcessoAoProcesso.BancaDaFase(fase, consulta.ProcessoId, consulta.BancaId) is { IsSuccess: true } resolvido
            ? resolvido.Value
            : AcessoAoProcesso.BancaDaFaseSemLugar(consulta.ProcessoId);

    private async Task<Result<DecisaoPermitida>> RecusarAsync(
        DecisaoDeAcesso decisao, ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        RegistroDecisaoAcesso? registroDaDecisao = RegistroDe(decisao);
        bool lugarSemResolver = registroDaDecisao is { ResourceId: null };
        if (registroDaDecisao is not null)
        {
            Guid? solicitada = lugarSemResolver && consulta.BancaId != Guid.Empty ? consulta.BancaId : null;
            await registro.RegistrarFinalAsync(registroDaDecisao, SituacaoDaBuscaDeConta.BuscaNaoExecutada, solicitada, cancellationToken)
                .ConfigureAwait(false);
        }

        ResultadoDoAcesso resultado = lugarSemResolver ? ResultadoDoAcesso.Negado : decisao.Resultado;

        return Result<DecisaoPermitida>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(
            resultado, ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(consulta.BancaId)));
    }

    // Sem sujeito não há decisão a registrar: a recusa é de autenticação.
    private static RegistroDecisaoAcesso? RegistroDe(DecisaoDeAcesso decisao) => decisao switch
    {
        DecisaoPermitida permitida => permitida.Registro,
        DecisaoNegada negada => negada.Registro,
        _ => null,
    };
}
