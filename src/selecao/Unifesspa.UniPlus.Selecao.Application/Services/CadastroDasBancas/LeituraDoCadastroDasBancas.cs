namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <param name="PorBanca">O cadastro de cada banca que tem um.</param>
/// <param name="ParametrosDasEntrevistas">Os parâmetros da entrevista das análises que os têm, pela primeira banca da análise.</param>
internal sealed record CadastrosDasAnalises(
    IReadOnlyDictionary<Guid, CadastroNaRevisao> PorBanca, IReadOnlyDictionary<Guid, DefinicaoDosParametrosDaEntrevista> ParametrosDasEntrevistas)
{
    /// <summary>Se a unidade encerrou a banca.</summary>
    internal bool EstaEncerrada(Guid bancaId) => PorBanca.GetValueOrDefault(bancaId)?.Cadastro.EstaEncerrada() == true;
}

/// <summary>O que a unidade mantém das bancas de várias análises, em duas consultas, seja qual for a quantidade de bancas.</summary>
public sealed class LeituraDoCadastroDasBancas(ICadastroDaBancaRepository cadastros, IParametrosDaEntrevistaRepository parametros)
{
    internal async Task<CadastrosDasAnalises> LerAsync(
        Guid processoId, IReadOnlyCollection<AnaliseComBancas> analises, CancellationToken cancellationToken) => new(
        await cadastros.ListarParaLeituraAsync(
            processoId, [.. analises.SelectMany(static analise => analise.Bancas).Select(static banca => banca.Id)], cancellationToken).ConfigureAwait(false),
        await parametros.ListarUltimasAsync(
            processoId, [.. analises.Select(static analise => analise.PrimeiraBancaId)], cancellationToken).ConfigureAwait(false));
}
