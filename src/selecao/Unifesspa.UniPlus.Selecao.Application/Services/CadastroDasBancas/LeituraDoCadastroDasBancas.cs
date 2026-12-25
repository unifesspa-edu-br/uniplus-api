namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <param name="PorBanca">O cadastro de cada banca que tem um.</param>
/// <param name="ParametrosDasEntrevistas">Os parâmetros da entrevista das análises que os têm, pela primeira banca da análise.</param>
/// <param name="ListasDeConferencia">A lista de conferência escolhida para as análises que têm uma, pela primeira banca da análise.</param>
internal sealed record CadastrosDasAnalises(
    IReadOnlyDictionary<Guid, CadastroNaRevisao> PorBanca, IReadOnlyDictionary<Guid, DefinicaoDosParametrosDaEntrevista> ParametrosDasEntrevistas,
    IReadOnlyDictionary<Guid, EscolhaDaListaDeConferencia> ListasDeConferencia)
{
    /// <summary>Se a unidade encerrou a banca.</summary>
    internal bool EstaEncerrada(Guid bancaId) => PorBanca.GetValueOrDefault(bancaId)?.Cadastro.EstaEncerrada() == true;
}

/// <summary>O que a unidade mantém das bancas de várias análises, em três consultas, seja qual for a quantidade de bancas.</summary>
public sealed class LeituraDoCadastroDasBancas(
    ICadastroDaBancaRepository cadastros, IParametrosDaEntrevistaRepository parametros, IEscolhaDaListaDeConferenciaRepository listas)
{
    internal async Task<CadastrosDasAnalises> LerAsync(
        Guid processoId, IReadOnlyCollection<AnaliseComBancas> analises, CancellationToken cancellationToken)
    {
        Guid[] primeiras = [.. analises.Select(static analise => analise.PrimeiraBancaId)];
        return new(
            await cadastros.ListarParaLeituraAsync(processoId,
                [.. analises.SelectMany(static analise => analise.Bancas).Select(static banca => banca.Id)], cancellationToken).ConfigureAwait(false),
            await parametros.ListarUltimasAsync(processoId, primeiras, cancellationToken).ConfigureAwait(false),
            await listas.ObterUltimasAsync(processoId, primeiras, cancellationToken).ConfigureAwait(false));
    }
}
