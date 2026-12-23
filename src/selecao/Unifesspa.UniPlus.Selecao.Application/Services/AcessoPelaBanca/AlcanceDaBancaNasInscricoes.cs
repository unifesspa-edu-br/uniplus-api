namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AlcanceDaBancaNasInscricoes(IComprovanteDaInscricaoRepository comprovantes)
{
    internal static FiltroDeModalidades? FiltroDa(ConfiguracaoVigente? versao, AtoAutorizadoDaBanca ato) =>
        versao is null ? null : BancasResolvidasDaConfiguracao.Das(versao.Configuracao).Buscar(ato.Vinculos.BancaId)?.Filtro;

    internal async Task<IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao>> ModalidadesAsync(
        FiltroDeModalidades filtro, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        filtro.Declarado
            ? await comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(ids, ct).ConfigureAwait(false)
            : new Dictionary<Guid, CodigosDeModalidadeDaInscricao>();

    internal static bool Alcanca(FiltroDeModalidades filtro, IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades, Guid id) =>
        !filtro.Declarado || (modalidades.TryGetValue(id, out CodigosDeModalidadeDaInscricao? codigos) && filtro.AlcancaInscricao(codigos));
}
