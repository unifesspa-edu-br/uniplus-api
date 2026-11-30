namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ProtecaoDoCatalogo;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O histórico das manifestações do item, contra o ciclo em que o item está.</summary>
public static class ListarManifestacoesDoItemDaProtecaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<ManifestacaoDaProtecaoDto>>> Handle(
        ListarManifestacoesDoItemDaProtecaoQuery query,
        ITipoDocumentoRepository tipos,
        IDadoCandidatoRepository dados,
        IManifestacaoDaProtecaoRepository manifestacoes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(manifestacoes);

        AprovacaoDaProtecao? circuito = await CircuitoAsync(query, tipos, dados, cancellationToken).ConfigureAwait(false);
        if (circuito is null)
        {
            return Result<IReadOnlyList<ManifestacaoDaProtecaoDto>>.Failure(ItemDaProtecaoNaoEncontrado.Do(query.Cadastro));
        }

        ItemDaProtecao item = new(query.Cadastro == CadastroDaProtecaoDoCatalogo.Dado ? CadastroDoCatalogo.Dado : CadastroDoCatalogo.TipoDocumento, query.Id);
        IReadOnlyList<ManifestacaoDaProtecaoDoCatalogo> eventos = await manifestacoes.ListarDoItemAsync(item, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ManifestacaoDaProtecaoDto>>.Success(HistoricoDasManifestacoes.De(eventos, circuito.Ciclo).ToDto());
    }

    // O circuito do item vivo, de onde vem o ciclo corrente; nulo quando o item não existe ou foi removido.
    private static async Task<AprovacaoDaProtecao?> CircuitoAsync(
        ListarManifestacoesDoItemDaProtecaoQuery query, ITipoDocumentoRepository tipos, IDadoCandidatoRepository dados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tipos);
        ArgumentNullException.ThrowIfNull(dados);

        return query.Cadastro switch
        {
            CadastroDaProtecaoDoCatalogo.TipoDocumento => (await tipos.ObterPorIdParaLeituraAsync(query.Id, cancellationToken).ConfigureAwait(false))?.Aprovacao,
            CadastroDaProtecaoDoCatalogo.Dado => (await dados.ObterPorIdParaLeituraAsync(query.Id, cancellationToken).ConfigureAwait(false))?.Aprovacao,
            _ => throw new ArgumentOutOfRangeException(nameof(query), query.Cadastro, "Cadastro desconhecido."),
        };
    }
}
