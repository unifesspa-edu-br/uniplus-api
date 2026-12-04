namespace Unifesspa.UniPlus.Selecao.Contracts;

public sealed record ProcessosQueCitamOfertaDeCurso(IReadOnlyList<string> JaPublicadosListados, int TotalDeJaPublicados, int NaoPublicados)
{
    public int Total => TotalDeJaPublicados + NaoPublicados;

    public string Relacao()
    {
        string quantidade = Total == 1 ? "1 processo seletivo" : $"{Total} processos seletivos";
        if (JaPublicadosListados.Count == 0 && TotalDeJaPublicados == 0)
        {
            return $"{quantidade} {NaoPublicadosPorExtenso()}";
        }

        string identificadores = string.Join(", ", JaPublicadosListados);
        return $"{quantidade}: {identificadores}{Complemento()}";
    }

    private string Complemento()
    {
        int restantes = Total - JaPublicadosListados.Count;
        if (restantes == 0)
        {
            return string.Empty;
        }

        if (restantes == NaoPublicados)
        {
            return $" e mais {restantes} {NaoPublicadosPorExtenso()}";
        }

        return NaoPublicados == 0 ? $" e mais {restantes}" : $" e mais {restantes}, dos quais {NaoPublicados} {NaoPublicadosPorExtenso()}";
    }

    private string NaoPublicadosPorExtenso() => NaoPublicados == 1 ? "não publicado" : "não publicados";
}
