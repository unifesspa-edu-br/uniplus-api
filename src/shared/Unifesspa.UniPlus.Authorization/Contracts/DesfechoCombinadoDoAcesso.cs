namespace Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Combina os desfechos das permissões alternativas.</summary>
public static class DesfechoCombinadoDoAcesso
{
    /// <summary>
    /// Diz se, depois deste desfecho, outra permissão ainda pode abrir o acesso: a negativa e o aceite pendente são da permissão conferida;
    /// a identidade incompleta e o impedimento valem para qualquer uma.
    /// </summary>
    public static bool AdmiteOutraPermissao(ResultadoDoAcesso resultado) =>
        resultado is ResultadoDoAcesso.Negado or ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente;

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
