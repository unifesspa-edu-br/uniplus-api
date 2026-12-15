namespace Unifesspa.UniPlus.Regras.Conferencia;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Conversão e reconciliação das comparações gravadas de um item.</summary>
public static class CondicoesDoItemDeConferencia
{
    public static IReadOnlyList<ComparacaoDoItemDeConferencia> Criar(PredicadoDnf predicado)
    {
        ArgumentNullException.ThrowIfNull(predicado);
        List<ComparacaoDoItemDeConferencia> linhas = [];
        for (int alternativa = 0; alternativa < predicado.Clausulas.Count; alternativa++)
        {
            IReadOnlyList<CondicaoDnf> comparacoes = predicado.Clausulas[alternativa].Condicoes;
            for (int posicao = 0; posicao < comparacoes.Count; posicao++)
                linhas.Add(ComparacaoDoItemDeConferencia.Criar(alternativa + 1, posicao + 1, comparacoes[posicao]));
        }
        return linhas;
    }

    public static PredicadoDnf Reconstruir(IEnumerable<ComparacaoDoItemDeConferencia> condicoes)
    {
        (int Alternativa, CondicaoDnf Condicao)[] linhas = condicoes.OrderBy(static c => c.Alternativa).ThenBy(static c => c.Posicao)
            .Select(static c => (c.Alternativa, c.ParaCondicaoDnf())).ToArray();
        Result<PredicadoDnf> resultado = PredicadoDnf.CriarDeCondicoesAgrupadas(linhas);
        return resultado.IsSuccess ? resultado.Value! : throw new InvalidOperationException(resultado.Error!.Message);
    }

    public static void Assumir(List<ComparacaoDoItemDeConferencia> existentes, IEnumerable<ComparacaoDoItemDeConferencia> declaradas)
    {
        ArgumentNullException.ThrowIfNull(existentes);
        ArgumentNullException.ThrowIfNull(declaradas);
        List<ComparacaoDoItemDeConferencia> mantidas = [];
        foreach (ComparacaoDoItemDeConferencia declarada in declaradas)
        {
            mantidas.Add(Reconciliar(existentes, declarada));
        }
        existentes.Clear();
        existentes.AddRange(mantidas);
    }
    private static ComparacaoDoItemDeConferencia Reconciliar(List<ComparacaoDoItemDeConferencia> existentes, ComparacaoDoItemDeConferencia declarada)
    {
        ComparacaoDoItemDeConferencia? existente = existentes.Find(c => c.Alternativa == declarada.Alternativa && c.Posicao == declarada.Posicao);
        if (existente is null) return declarada;
        existente.Assumir(declarada);
        return existente;
    }
}
