namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// As modalidades da convocação que as bancas de uma gravação declaram, lidas do cadastro vivo numa só consulta e copiadas por
/// código e identificador de origem. O domínio não consulta o cadastro: recebe a busca já resolvida.
/// </summary>
internal sealed class ModalidadesDaConvocacaoLidas(IModalidadeReader modalidades)
{
    private IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> _vivas = new Dictionary<string, ModalidadeDaConvocacaoCopiada>();

    /// <summary>Lê, numa só consulta, os códigos distintos das listas declaradas pelas bancas, as ausentes ignoradas; sem código citado, o cadastro não é consultado.</summary>
    public async Task LerAsync(IEnumerable<IReadOnlyList<string>?> declaracoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);

        string[] distintos = [.. declaracoes.SelectMany(static declarada => declarada ?? []).Distinct(StringComparer.Ordinal)];
        _vivas = distintos.Length == 0
            ? new Dictionary<string, ModalidadeDaConvocacaoCopiada>()
            : Copias(await modalidades.ListarVivosPorCodigosAsync(distintos, cancellationToken).ConfigureAwait(false));
    }

    internal static Dictionary<string, ModalidadeDaConvocacaoCopiada> Copias(IEnumerable<ModalidadeView> vivas) =>
        vivas.ToDictionary(static modalidade => modalidade.Codigo, static modalidade => ModalidadeDaConvocacaoCopiada.Criar(modalidade.Codigo, modalidade.Id), StringComparer.Ordinal);

    /// <summary>
    /// As modalidades declaradas pela banca, ou as recusas de código desconhecido e de código repetido; ausente quando a banca não
    /// declara o filtro.
    /// </summary>
    public Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>>? Resolver(IReadOnlyList<string>? declaradas, string campoDaBanca, string citacao) =>
        declaradas is null
            ? null
            : ModalidadesDaBanca.Resolver(declaradas, codigo => _vivas.GetValueOrDefault(codigo), campoDaBanca, citacao);

    /// <summary>As listas de códigos que uma banca declara: a da própria banca e a de cada item de conferência.</summary>
    public static IEnumerable<IReadOnlyList<string>?> ListasDaBanca(IReadOnlyList<string>? daBanca, IReadOnlyList<ItemDeConferenciaInput>? itens) =>
        [daBanca, .. (itens ?? []).Select(static item => item.ModalidadesDaConvocacao)];

    /// <summary>
    /// Os itens de conferência declarados pela banca, com as modalidades copiadas do cadastro, ou as recusas da chave, do texto e
    /// das modalidades de cada item. A banca que omite os itens fica sem nenhum.
    /// </summary>
    public Result<IReadOnlyList<ItemDeConferencia>> ResolverItens(IReadOnlyList<ItemDeConferenciaInput>? itens, string campoDaBanca, string citacao) =>
        ItensDeConferenciaDaBanca.Resolver(
            [.. (itens ?? []).Select(static item => new ItemDeConferenciaDeclarado(item.Chave, item.Texto, item.ModalidadesDaConvocacao))],
            codigo => _vivas.GetValueOrDefault(codigo),
            campoDaBanca,
            citacao);

    /// <summary>As modalidades da própria banca e os itens de conferência dela, resolvidos no cadastro lido, com as recusas de cada um.</summary>
    public CompetenciaDaBancaDeclarada ResolverCompetencia(
        IReadOnlyList<string>? daBanca, IReadOnlyList<ItemDeConferenciaInput>? itens, string campoDaBanca, string citacao) =>
        new(Resolver(daBanca, campoDaBanca, citacao), ResolverItens(itens, campoDaBanca, citacao));
}
