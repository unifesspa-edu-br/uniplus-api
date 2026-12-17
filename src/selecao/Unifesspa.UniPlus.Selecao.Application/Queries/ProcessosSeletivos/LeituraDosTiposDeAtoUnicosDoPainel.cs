namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Abstractions;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Domain.ValueObjects;

using Services;

/// <summary>Resolve os tipos de ato únicos para o painel no dia institucional da consulta.</summary>
public sealed class LeituraDosTiposDeAtoUnicosDoPainel(
    IProcessoSeletivoRepository processoSeletivoRepository, ResolucaoDosTiposDeAtoUnicos tiposDeAto, TimeProvider relogio)
{
    internal async Task<TiposDeAtoUnicosPorObjeto> LerAsync(
        ProcessoSeletivo processo, TimeZoneInfo? fusoInstitucional, IReadOnlyDictionary<string, TipoDeAtoCongelado> tiposCongelados, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> atosDaLinhagem = await processoSeletivoRepository
            .ObterAtosCriadoresAsync(processo.Id, cancellationToken)
            .ConfigureAwait(false);

        return await tiposDeAto
            .ParaChecklistAsync(processo, atosDaLinhagem, ResolucaoDosTiposDeAtoUnicos.Hoje(relogio, fusoInstitucional), tiposCongelados, cancellationToken)
            .ConfigureAwait(false);
    }
}
