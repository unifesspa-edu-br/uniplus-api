namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;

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

    /// <summary>Resolve os itens de conferência declarados pela banca.</summary>
    public static Result<IReadOnlyList<ItemDeConferencia>> ResolverItens(IReadOnlyList<ItemDeConferenciaInput>? itens, string campoDaBanca)
    {
        Result<IReadOnlyList<ItemDeConferencia>> resultado = ItensDeConferenciaDaBanca.Resolver(
            [.. (itens ?? []).Select(static item => new ItemDeConferenciaDeclarado(item.Chave, item.Texto,
                item.Condicoes?.Select(alternativa => (IReadOnlyList<CondicaoSobreDadoNoDocumento>)[.. (alternativa ?? []).Select(condicao =>
                    new CondicaoSobreDadoNoDocumento(condicao?.Dado, condicao?.Operador,
                        condicao is null || condicao.Valor.ValueKind == JsonValueKind.Undefined ? null : condicao.Valor))]).ToArray()))], campoDaBanca);
        return resultado.IsSuccess ? resultado : Result<IReadOnlyList<ItemDeConferencia>>.ValidationFailure(
            [.. resultado.Errors.Select(static erro => erro with { Field = erro.Field?.Replace(".codigoDoDado", ".dado", StringComparison.Ordinal) })]);
    }

    /// <summary>As modalidades da própria banca e os itens de conferência dela, resolvidos no cadastro lido, com as recusas de cada um.</summary>
    public Result<CompetenciaDaBancaDeclarada> ResolverCompetencia(
        IReadOnlyList<string>? daBanca, IReadOnlyList<ItemDeConferenciaInput>? itens, string campoDaBanca, string citacao)
    {
        Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>>? modalidades = Resolver(daBanca, campoDaBanca, citacao);
        Result<IReadOnlyList<ItemDeConferencia>> itensResolvidos = ResolverItens(itens, campoDaBanca);
        FieldError[] erros = [.. modalidades?.Errors ?? [], .. itensResolvidos.Errors];
        return erros.Length > 0
            ? Result<CompetenciaDaBancaDeclarada>.ValidationFailure(erros)
            : Result<CompetenciaDaBancaDeclarada>.Success(new(modalidades?.Value, itensResolvidos.Value!));
    }
}
