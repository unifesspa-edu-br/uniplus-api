namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListarAnalisesComBancasQueryHandler(
    AcessoAsAnalisesDaFase acesso, IVerificadorDeAcesso verificador, IFormaDeEncaminhamentoRepository formas,
    SituacaoAtualDasBancas bancas, LeituraDoCadastroDasBancas cadastros, TimeProvider relogio)
{
    public async Task<Result<AnalisesComBancasDto>> Handle(ListarAnalisesComBancasQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        AnalisesAlcancadas alcancadas = await acesso.ExigirAsync(
            verificador, (query.ProcessoId, query.FaseId), static _ => true, PermissaoSelecao.BancasConsultar,
            unidade => AcessoAoProcesso.ResourceDaFase(unidade, query.ProcessoId), cancellationToken).ConfigureAwait(false);

        return alcancadas.Resultado == ResultadoDoAcesso.Permitido
            ? Result<AnalisesComBancasDto>.Success(await ProjetarAsync(query, alcancadas.Analises, cancellationToken).ConfigureAwait(false))
            : Result<AnalisesComBancasDto>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(alcancadas.Resultado, AcessoAoProcesso.NaoEncontrado()));
    }

    private async Task<AnalisesComBancasDto> ProjetarAsync(
        ListarAnalisesComBancasQuery query, IReadOnlyList<AnaliseNaUnidade> alcancadas, CancellationToken cancellationToken)
    {
        AnaliseComBancas[] analises = [.. alcancadas.Select(static item => item.Analise)];
        IReadOnlyDictionary<Guid, FormaEmVigor> emVigor = await formas.ObterEmVigorAsync(
            query.ProcessoId, [.. analises.Where(static analise => analise.AceitaFormaDeEncaminhamento).Select(static analise => analise.PrimeiraBancaId)],
            cancellationToken).ConfigureAwait(false);
        HashSet<UnidadeDaFase> ondeAltera = await OndePodeAlterarAsync(query.ProcessoId, alcancadas, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes = await bancas.LerAsync(
            query.ProcessoId, query.FaseId, analises, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        CadastrosDasAnalises daUnidade = await cadastros.LerAsync(query.ProcessoId, analises, cancellationToken).ConfigureAwait(false);

        return new([.. alcancadas.Select(item => ProjecaoDaFormaDeEncaminhamento.NaLista(
            item.Analise, item.DadosDaUnidade, emVigor.GetValueOrDefault(item.Analise.PrimeiraBancaId), ondeAltera.Contains(item.Unidade),
            situacoes, daUnidade, analises))]);
    }

    private async Task<HashSet<UnidadeDaFase>> OndePodeAlterarAsync(
        Guid processoId, IReadOnlyList<AnaliseNaUnidade> alcancadas, CancellationToken cancellationToken)
    {
        HashSet<UnidadeDaFase> permitidas = [];
        foreach (UnidadeDaFase unidade in alcancadas.Select(static item => item.Unidade).Distinct())
        {
            ResultadoDoAcesso alteracao = await verificador.PodeAsync(
                PermissaoSelecao.BancasDesignar.Requisito, AcessoAoProcesso.ResourceDaFase(unidade, processoId), cancellationToken).ConfigureAwait(false);
            if (alteracao == ResultadoDoAcesso.Permitido)
            {
                permitidas.Add(unidade);
            }
        }

        return permitidas;
    }
}
