namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed class ConjuntoApurado
{
    public ConjuntoApurado(IEnumerable<LinhaApurada> linhas)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        LinhaApurada[] ordenadas = [.. linhas.OrderBy(static linha => linha.InscricaoId)];
        if (ordenadas.DistinctBy(static linha => linha.InscricaoId).Count() != ordenadas.Length)
            throw new ArgumentException("Há inscrições repetidas no conjunto.", nameof(linhas));
        Itens = Array.AsReadOnly(ordenadas);
    }

    public IReadOnlyList<LinhaApurada> Itens { get; }
    public int Total => Itens.Count;
    public ConjuntoApurado Filtrar(FiltroDaApuracao filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return new(Itens.Where(filtro.Admite));
    }
}
