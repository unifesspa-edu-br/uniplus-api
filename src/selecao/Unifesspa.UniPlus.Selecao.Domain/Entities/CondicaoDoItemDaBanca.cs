namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Uma comparação de uma alternativa declarada para o item.</summary>
public sealed class CondicaoDoItemDaBanca
{
    private readonly List<ValorDaCondicaoDoItem> _valores = [];

    public Guid Id { get; private init; }
    public int Alternativa { get; private init; }
    public int Posicao { get; private init; }
    public string CodigoDoDado { get; private set; } = string.Empty;
    public Operador Operador { get; private set; }
    public string? ValorTexto { get; private set; }
    public long? ValorInteiro { get; private set; }
    public bool? ValorBooleano { get; private set; }
    public IReadOnlyCollection<ValorDaCondicaoDoItem> Valores => _valores.AsReadOnly();

    private CondicaoDoItemDaBanca() { }

    internal static CondicaoDoItemDaBanca Criar(int alternativa, int posicao, CondicaoDnf condicao)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(alternativa, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);
        ArgumentNullException.ThrowIfNull(condicao);
        CondicaoDoItemDaBanca linha = new() { Id = Guid.CreateVersion7(), Alternativa = alternativa, Posicao = posicao };
        linha.Atribuir(condicao);
        return linha;
    }

    private void Atribuir(CondicaoDnf condicao)
    {
        CodigoDoDado = condicao.Dado;
        Operador = condicao.Operador;
        JsonElement valor = condicao.Valor;
        ValorTexto = valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
        ValorInteiro = valor.ValueKind == JsonValueKind.Number ? valor.GetInt64() : null;
        ValorBooleano = valor.ValueKind is JsonValueKind.True or JsonValueKind.False ? valor.GetBoolean() : null;
        if (valor.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement elemento in valor.EnumerateArray())
            {
                _valores.Add(ValorDaCondicaoDoItem.Criar(_valores.Count + 1, elemento.GetString()!));
            }
        }
    }

    internal void Assumir(CondicaoDoItemDaBanca declarada)
    {
        CodigoDoDado = declarada.CodigoDoDado;
        Operador = declarada.Operador;
        ValorTexto = declarada.ValorTexto;
        ValorInteiro = declarada.ValorInteiro;
        ValorBooleano = declarada.ValorBooleano;
        List<ValorDaCondicaoDoItem> mantidos = [.. declarada.Valores.Select(Reaproveitar)];
        _valores.Clear();
        _valores.AddRange(mantidos);
    }

    private ValorDaCondicaoDoItem Reaproveitar(ValorDaCondicaoDoItem declarado)
    {
        ValorDaCondicaoDoItem? existente = _valores.Find(valor => valor.Posicao == declarado.Posicao);
        if (existente is null) return declarado;
        existente.Assumir(declarado);
        return existente;
    }

    internal CondicaoDnf ParaCondicaoDnf()
    {
        object valor = Operador is Operador.AlgumDe or Operador.NenhumDe
            ? _valores.OrderBy(static item => item.Posicao).Select(static item => item.Texto).ToArray()
            : (object?)ValorTexto ?? ValorInteiro ?? (object?)ValorBooleano
                ?? throw new InvalidOperationException("A condição não possui valor escalar.");
        Result<CondicaoDnf> resultado = CondicaoDnf.Criar(CodigoDoDado, Operador, JsonSerializer.SerializeToElement(valor));
        return resultado.IsSuccess ? resultado.Value! : throw new InvalidOperationException(resultado.Error!.Message);
    }

    internal static PredicadoDnf Reconstruir(IEnumerable<CondicaoDoItemDaBanca> condicoes)
    {
        (int Alternativa, CondicaoDnf Condicao)[] linhas = condicoes.OrderBy(static c => c.Alternativa).ThenBy(static c => c.Posicao)
            .Select(static c => (c.Alternativa, c.ParaCondicaoDnf())).ToArray();
        Result<PredicadoDnf> resultado = PredicadoDnf.CriarDeCondicoesAgrupadas(linhas);
        return resultado.IsSuccess ? resultado.Value! : throw new InvalidOperationException(resultado.Error!.Message);
    }
}
