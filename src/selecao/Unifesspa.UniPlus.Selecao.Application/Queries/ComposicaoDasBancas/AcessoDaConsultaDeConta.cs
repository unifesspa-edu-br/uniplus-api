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
/// Decide se quem consulta a conta pode designar na banca do endereço: confere o lugar da banca e a unidade da fase, lidos
/// juntos da versão publicada vigente, e a permissão de designar na unidade da fase, que vale para qualquer banca dessa
/// unidade. Fase, etapa ou banca que não se resolve, endereço divergente e permissão só em outra unidade recebem a mesma
/// recusa de banca não encontrada. A versão publicada que não se lê devolve a falha da leitura, sem a recusa de banca e sem
/// decisão de acesso a registrar. A recusa é registrada uma só vez, com a busca não executada; a decisão permitida segue
/// para o registro da consulta.
/// </summary>
public sealed class AcessoDaConsultaDeConta(
    IVerificadorDeAcesso verificador,
    LeituraDaDesignacao leitura,
    IRegistroDaConsultaDeConta registro)
{
    public async Task<Result<DecisaoPermitida>> DecidirAsync(ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        Result<BancasPublicadas?> publicadas = await leitura.BancasPublicadasAsync(consulta.ProcessoId, cancellationToken).ConfigureAwait(false);

        return publicadas.IsFailure
            ? Result<DecisaoPermitida>.Failure(publicadas.Error!)
            : await DecidirNaVersaoAsync(publicadas.Value, consulta, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DecisaoPermitida>> DecidirNaVersaoAsync(
        BancasPublicadas? publicadas, ConsultarContaParaDesignacaoQuery consulta, CancellationToken cancellationToken)
    {
        UnidadeDaFase? fase = FaseDaBanca(publicadas, consulta);
        ResourceContext? resource = ResourceDaBanca(fase, consulta);
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(PermissaoSelecao.BancasDesignar.Requisito, resource, cancellationToken)
            .ConfigureAwait(false);

        return decisao is DecisaoPermitida { Registro.ResourceId: not null } permitida
            ? Result<DecisaoPermitida>.Success(permitida)
            : await RecusarAsync(decisao, consulta, cancellationToken).ConfigureAwait(false);
    }

    // A banca só vale no lugar em que a versão publicada a declara, a fase ou a etapa do endereço, e a unidade vem dessa mesma versão.
    private static UnidadeDaFase? FaseDaBanca(BancasPublicadas? publicadas, ConsultarContaParaDesignacaoQuery consulta) =>
        publicadas?.Bancas.Buscar(consulta.BancaId) is { } banca && banca.FaseId == consulta.FaseId && banca.EtapaId == consulta.EtapaId
            ? publicadas.DaBanca(banca)
            : null;

    // Sem o lugar resolvido o resource não leva unidade nem banca, e o ponto de decisão o nega por falta do escopo.
    private static ResourceContext? ResourceDaBanca(UnidadeDaFase? fase, ConsultarContaParaDesignacaoQuery consulta) =>
        fase is not null && AcessoAoProcesso.BancaDaFase(fase, consulta.ProcessoId, consulta.BancaId, ClassificacaoDeProtecao.Interno) is { IsSuccess: true } resolvido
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
