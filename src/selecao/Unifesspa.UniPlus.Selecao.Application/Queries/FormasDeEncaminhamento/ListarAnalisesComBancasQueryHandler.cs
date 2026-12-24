namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListarAnalisesComBancasQueryHandler(
    IVerificadorDeAcesso acesso, IUnidadeDaFaseNaVersaoVigente fases, AnalisesNaVersaoVigente analises, IFormaDeEncaminhamentoRepository formas)
{
    public async Task<Result<AnalisesComBancasDto>> Handle(ListarAnalisesComBancasQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ResultadoDoAcesso decisao = await AcessoAoProcesso.ExigirNaFaseAsync(
            acesso, fases, query.ProcessoId, query.FaseId, PermissaoSelecao.BancasConsultar.Requisito, cancellationToken).ConfigureAwait(false);
        if (decisao != ResultadoDoAcesso.Permitido)
        {
            return Result<AnalisesComBancasDto>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(decisao, AcessoAoProcesso.NaoEncontrado()));
        }

        Result<IReadOnlyList<AnaliseComBancas>> daFase = await analises.DaFaseAsync(query.ProcessoId, query.FaseId, cancellationToken).ConfigureAwait(false);
        return daFase.IsFailure
            ? Result<AnalisesComBancasDto>.Failure(daFase.Error!)
            : Result<AnalisesComBancasDto>.Success(await ProjetarAsync(query, daFase.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<AnalisesComBancasDto> ProjetarAsync(
        ListarAnalisesComBancasQuery query, IReadOnlyList<AnaliseComBancas> daFase, CancellationToken cancellationToken)
    {
        AnaliseComBancas[] comForma = [.. daFase.Where(static analise => analise.AceitaFormaDeEncaminhamento)];
        IReadOnlyDictionary<Guid, FormaEmVigor> emVigor = await formas.ObterEmVigorAsync(
            query.ProcessoId, [.. comForma.Select(static analise => analise.PrimeiraBancaId)], cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso alteracao = await AcessoAoProcesso.PodeNaFaseAsync(
            acesso, fases, query.ProcessoId, query.FaseId, PermissaoSelecao.BancasDesignar, cancellationToken).ConfigureAwait(false);
        return new(
            alteracao == ResultadoDoAcesso.Permitido,
            [.. comForma.Select(analise => ProjecaoDaFormaDeEncaminhamento.NaLista(analise, emVigor[analise.PrimeiraBancaId]))]);
    }
}
