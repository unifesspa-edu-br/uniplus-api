namespace Unifesspa.UniPlus.Selecao.Application.Commands.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Registra o modo de distribuição que a unidade decidiu. Bloqueia o processo e depois a primeira banca da análise, a mesma ordem de
/// quem leva as pessoas às bancas: ou a pessoa é distribuída antes da mudança, ou espera e segue o modo novo.
/// </summary>
public sealed class DefinirFormaDeEncaminhamentoCommandHandler(
    IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, IProcessoSeletivoRepository processos, AnalisesNaVersaoVigente analises,
    IFormaDeEncaminhamentoRepository formas, AutoriaDoAto autoria, IUnitOfWork unidade)
{
    public async Task<Result<FormaDeEncaminhamentoLidaDto>> Handle(DefinirFormaDeEncaminhamentoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result permitido = await ConferirRevisaoEAcessoAsync(comando, cancellationToken).ConfigureAwait(false);
        if (permitido.IsFailure)
        {
            return Result<FormaDeEncaminhamentoLidaDto>.Failure(permitido.Error!);
        }

        await processos.TravarParaLeituraAsync(comando.Lugar.ProcessoId, cancellationToken).ConfigureAwait(false);
        Result<AnaliseComBancas> analise = await analises.DaBancaAsync(comando.Lugar, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = analise.IsFailure ? analise.Errors : analise.Value!.RecusasDaDefinicao(comando.Forma);
        return recusas.Count > 0
            ? Result<FormaDeEncaminhamentoLidaDto>.ValidationFailure(recusas)
            : await DefinirAsync(comando.Lugar, comando.Forma!.Value, comando.Precondicao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirRevisaoEAcessoAsync(DefinirFormaDeEncaminhamentoCommand comando, CancellationToken cancellationToken)
    {
        Result informada = FormaEmVigor.ExigirRevisaoInformada(comando.Precondicao);
        return informada.IsFailure
            ? informada
            : await AcessoAoProcesso.ExigirNaBancaAsync(
                (acesso, fases), comando.Lugar.ParaOAcesso(), PermissaoSelecao.BancasDesignar,
                ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.Lugar.BancaDeclaradaId), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<FormaDeEncaminhamentoLidaDto>> DefinirAsync(
        LugarDaAnalise lugar, FormaDeEncaminhamento forma, PrecondicaoIfMatch precondicao, CancellationToken cancellationToken)
    {
        Guid banca = lugar.BancaDeclaradaId;
        await formas.TravarAsync(lugar.ProcessoId, banca, cancellationToken).ConfigureAwait(false);
        FormaEmVigor emVigor = (await formas.ObterEmVigorAsync(lugar.ProcessoId, [banca], cancellationToken).ConfigureAwait(false))[banca];
        Result atualizada = emVigor.ConferirRevisao(precondicao);
        if (atualizada.IsFailure)
        {
            return Result<FormaDeEncaminhamentoLidaDto>.Failure(atualizada.Error!);
        }

        await RegistrarSeMudarAsync(lugar, emVigor, forma, cancellationToken).ConfigureAwait(false);
        return Result<FormaDeEncaminhamentoLidaDto>.Success(ProjecaoDaFormaDeEncaminhamento.ComHistorico(
            await formas.ListarMudancasAsync(lugar.ProcessoId, banca, cancellationToken).ConfigureAwait(false)));
    }

    private async Task RegistrarSeMudarAsync(
        LugarDaAnalise lugar, FormaEmVigor emVigor, FormaDeEncaminhamento forma, CancellationToken cancellationToken)
    {
        if (emVigor.MudaPara(forma))
        {
            formas.Adicionar(DefinicaoDaFormaDeEncaminhamento.Registrar(
                lugar.ProcessoId, lugar.BancaDeclaradaId, emVigor, forma, autoria.AutoraComNome(), autoria.Agora()));
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
