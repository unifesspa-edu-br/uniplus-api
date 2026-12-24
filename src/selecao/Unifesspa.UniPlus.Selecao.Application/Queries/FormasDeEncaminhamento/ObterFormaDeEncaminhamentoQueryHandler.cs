namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class ObterFormaDeEncaminhamentoQueryHandler(
    IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases, AnalisesNaVersaoVigente analises, IFormaDeEncaminhamentoRepository formas)
{
    public async Task<Result<FormaDeEncaminhamentoLidaDto>> Handle(ObterFormaDeEncaminhamentoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        LugarDaAnalise lugar = query.Lugar;
        DomainError naoEncontrada = ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(lugar.BancaDeclaradaId);
        Result permitido = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), lugar.ParaOAcesso(), PermissaoSelecao.BancasConsultar, naoEncontrada, cancellationToken).ConfigureAwait(false);
        if (permitido.IsFailure)
        {
            return Result<FormaDeEncaminhamentoLidaDto>.Failure(permitido.Error!);
        }

        Result<AnaliseComBancas> analise = await analises.DaBancaAsync(lugar, cancellationToken).ConfigureAwait(false);
        return analise is { IsSuccess: true, Value.AceitaFormaDeEncaminhamento: true }
            ? await LerAsync(lugar, cancellationToken).ConfigureAwait(false)
            : Result<FormaDeEncaminhamentoLidaDto>.Failure(analise.Error ?? naoEncontrada);
    }

    private async Task<Result<FormaDeEncaminhamentoLidaDto>> LerAsync(LugarDaAnalise lugar, CancellationToken cancellationToken)
    {
        IReadOnlyList<DefinicaoDaFormaDeEncaminhamento> mudancas = await formas
            .ListarMudancasAsync(lugar.ProcessoId, lugar.BancaDeclaradaId, cancellationToken).ConfigureAwait(false);
        return Result<FormaDeEncaminhamentoLidaDto>.Success(ProjecaoDaFormaDeEncaminhamento.ComHistorico(mudancas));
    }
}
