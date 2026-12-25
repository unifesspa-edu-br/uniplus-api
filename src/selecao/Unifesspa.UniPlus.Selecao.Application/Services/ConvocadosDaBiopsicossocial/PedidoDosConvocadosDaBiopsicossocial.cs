namespace Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os filtros pedidos, já lidos, e as recusas que eles têm por si. O que veio em branco não filtra.</summary>
internal sealed record PedidoDosConvocadosDaBiopsicossocial
{
    internal string? TipoDeDeficiencia { get; private init; }

    internal string? Modalidade { get; private init; }

    internal TermoDaBuscaNosCadastros? Busca { get; private init; }

    /// <summary>O texto procurado, na forma em que se compara.</summary>
    internal string? TextoProcurado { get; private init; }

    internal IReadOnlyList<FieldError> Recusas { get; private init; } = [];

    /// <summary>Se é preciso ler o nome ou a deficiência de todos, e não só de quem a página mostra.</summary>
    internal bool LeDadoDeTodos => ProcuraNasConvocacoes.LeDadoDeTodos(TipoDeDeficiencia, Busca);

    internal static PedidoDosConvocadosDaBiopsicossocial De(FiltrosDosConvocadosDaBiopsicossocial filtros)
    {
        Result<TermoDaBuscaNosCadastros>? busca = Informado(filtros.Busca) is { } digitado ? TermoDaBuscaNosCadastros.Criar(digitado) : null;
        return new()
        {
            TipoDeDeficiencia = Informado(filtros.TipoDeDeficiencia),
            Modalidade = Informado(filtros.Modalidade),
            Busca = busca?.Value,
            TextoProcurado = FormaParaComparacao.Termo(filtros.Busca),
            Recusas = busca is { IsFailure: true } ? [new("busca", busca.Error!)] : [],
        };
    }

    private static string? Informado(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto;

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(PedidoDosConvocadosDaBiopsicossocial);
}
