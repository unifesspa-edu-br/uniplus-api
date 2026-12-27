namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// O que a proposta aceita de nota do ENEM, usado pela conferência da proposta e pela leitura do julgamento, para a tela
/// não oferecer o que a proposta recusa.
/// </summary>
public static class EdicoesQueAceitamNota
{
    public static bool TipoAceita(TipoMotivoDeDecisao tipo) => tipo == TipoMotivoDeDecisao.Classificacao;

    public static bool Indicada(ContextoDasNotasDaProposta contexto, string? codigo)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return !string.IsNullOrWhiteSpace(codigo) &&
            (contexto.Impedimento?.Code == JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota ||
             contexto.EdicoesIndicadas.Any(edicao => edicao.Codigo == codigo));
    }

    public static bool Eliminada(ContextoDasNotasDaProposta contexto, string codigo)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return contexto.Avaliacoes.Any(a => a.Edicao.Codigo == codigo) &&
            contexto.Avaliacoes.Where(a => a.Edicao.Codigo == codigo).All(a => a.TodasAsLinhasEliminadasNoCurso);
    }

    public static bool ExigeCincoAreas(AvaliacaoParaProposta avaliacao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        return !avaliacao.TodasAsLinhasEliminadasNoCurso && avaliacao.Vigente is null;
    }

    public static bool Aceita(ContextoDasNotasDaProposta contexto, string codigo) =>
        contexto is not null && contexto.Impedimento is null && Indicada(contexto, codigo) && !Eliminada(contexto, codigo);

    public static bool ExigeCincoAreas(ContextoDasNotasDaProposta contexto, string codigo)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return contexto.Avaliacoes.Any(a => a.Edicao.Codigo == codigo && ExigeCincoAreas(a));
    }
}
