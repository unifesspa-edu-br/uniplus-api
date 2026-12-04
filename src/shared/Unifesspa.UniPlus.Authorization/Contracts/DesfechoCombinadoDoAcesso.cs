namespace Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Combina os desfechos das permissões alternativas.</summary>
public static class DesfechoCombinadoDoAcesso
{
    /// <summary>Devolve o desfecho de maior prioridade entre as decisões.</summary>
    public static ResultadoDoAcesso De(IEnumerable<DecisaoDeAcesso> decisoes)
    {
        ArgumentNullException.ThrowIfNull(decisoes);
        ResultadoDoAcesso[] resultados = [.. decisoes.Select(static decisao => decisao.Resultado)];
        if (resultados.Contains(ResultadoDoAcesso.Permitido)) return ResultadoDoAcesso.Permitido;
        if (resultados.Contains(ResultadoDoAcesso.IdentidadeIncompleta)) return ResultadoDoAcesso.IdentidadeIncompleta;
        if (resultados.Contains(ResultadoDoAcesso.Impedido)) return ResultadoDoAcesso.Impedido;
        return resultados.Contains(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)
            ? ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente : ResultadoDoAcesso.Negado;
    }
}
