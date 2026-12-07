namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using System.Globalization;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public sealed record PosicoesEnviadas
{
    internal PosicoesEnviadas(
        IReadOnlyList<string> itens, IReadOnlyList<string> grupos,
        IReadOnlyDictionary<string, IReadOnlyList<string>> subitensPorGrupo,
        IReadOnlyList<string> paginas, IReadOnlyList<int> termos)
    {
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(subitensPorGrupo);
        ArgumentNullException.ThrowIfNull(paginas);
        ArgumentNullException.ThrowIfNull(termos);
        Itens = Array.AsReadOnly(itens.ToArray());
        Grupos = Array.AsReadOnly(grupos.ToArray());
        SubitensPorGrupo = new System.Collections.ObjectModel.ReadOnlyDictionary<string, IReadOnlyList<string>>(
            subitensPorGrupo.ToDictionary(static par => par.Key, static par => (IReadOnlyList<string>)Array.AsReadOnly(par.Value.ToArray()), StringComparer.Ordinal));
        Paginas = Array.AsReadOnly(paginas.ToArray());
        Termos = Array.AsReadOnly(termos.ToArray());
    }

    internal static PosicoesEnviadas Nenhuma => new([], [], new Dictionary<string, IReadOnlyList<string>>(), [], []);

    public static PosicoesEnviadas DosItensEnviados(IReadOnlyList<string> dados, IReadOnlyList<string> grupos,
        IReadOnlyDictionary<string, IReadOnlyList<string>> subitensPorGrupo) => new(dados, grupos, subitensPorGrupo, [], []);

    public static PosicoesEnviadas DasPaginasEnviadas(IReadOnlyList<string> paginas) =>
        new([], [], new Dictionary<string, IReadOnlyList<string>>(), paginas, []);

    public static PosicoesEnviadas DosTermosEnviados(IReadOnlyList<TermoDeclarado?> termos) =>
        new([], [], new Dictionary<string, IReadOnlyList<string>>(), [],
            [.. termos.Select((termo, indice) => (termo, indice)).Where(static par => par.termo is not null).OrderBy(static par => par.termo!.Ordem).Select(static par => par.indice)]);

    internal IReadOnlyList<string> Itens { get; }
    internal IReadOnlyList<string> Grupos { get; }
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> SubitensPorGrupo { get; }
    internal IReadOnlyList<string> Paginas { get; }
    internal IReadOnlyList<int> Termos { get; }

    internal string? CaminhoEnviado(ColetaDoFormulario coleta, RegraDoFormulario regra)
    {
        ArgumentNullException.ThrowIfNull(coleta);
        ArgumentNullException.ThrowIfNull(regra);
        string caminho = regra.Caminho;
        if (LerPosicao(caminho, "itens[", out int item, out int fim))
            return Traduzir(caminho, fim, "itens", coleta.Itens.Select(static i => i.DadoCodigo).ToArray(), Itens, item);
        if (LerPosicao(caminho, "paginas[", out int pagina, out fim))
            return Traduzir(caminho, fim, "paginas", coleta.Secoes.Select(static p => p.Codigo).ToArray(), Paginas, pagina);
        if (LerPosicao(caminho, "termos[", out int termo, out fim))
            return termo < Termos.Count ? $"termos[{Termos[termo]}]{caminho[fim..]}" : null;
        return CaminhoDoGrupo(coleta, caminho);
    }

    internal string? CampoDaCitacao(ColetaDoFormulario coleta, RegraDoFormulario regra, string posicao)
    {
        string? caminho = CaminhoEnviado(coleta, regra);
        if (caminho is null) return null;
        const string codigoDoDado = ".codigoDoDado";
        const string codigosDosDados = ".codigosDosDados";
        string campo = posicao.EndsWith(codigoDoDado, StringComparison.Ordinal) ? posicao[..^codigoDoDado.Length] + ".dado"
            : posicao.EndsWith(codigosDosDados, StringComparison.Ordinal) ? posicao[..^codigosDosDados.Length] + ".dados" : posicao;
        const string obrigatoriedade = "obrigatoriedade.quando";
        if (campo.StartsWith(obrigatoriedade + "[", StringComparison.Ordinal))
            campo = "obrigatoriedade.predicado" + campo[obrigatoriedade.Length..];
        return caminho.StartsWith("paginas[", StringComparison.Ordinal) ? $"{caminho}.{campo}" : $"{caminho}.{DadoColetadoInput.CaminhoDasRegras}.{campo}";
    }

    private string? CaminhoDoGrupo(ColetaDoFormulario coleta, string caminho)
    {
        if (!LerPosicao(caminho, "grupos[", out int indice, out int fim) || indice >= coleta.Grupos.Count)
            return null;
        GrupoDoGrafo grupo = coleta.Grupos[indice];
        int posicao = PosicaoDe(Grupos, grupo.Codigo);
        if (posicao < 0) return null;
        string restante = caminho[fim..];
        if (!restante.StartsWith(".subitens[", StringComparison.Ordinal)) return $"grupos[{posicao}]{restante}";
        if (!LerPosicao(restante, ".subitens[", out int subitem, out int fimDoSubitem)
            || !SubitensPorGrupo.TryGetValue(grupo.Codigo, out IReadOnlyList<string>? enviados)) return null;
        string? traduzido = Traduzir(restante, fimDoSubitem, "subitens", grupo.Subitens.Select(static s => s.DadoCodigo).ToArray(), enviados, subitem);
        return traduzido is null ? null : $"grupos[{posicao}].{traduzido}";
    }

    private static string? Traduzir(string caminho, int fim, string parte, string[] declarados, IReadOnlyList<string> enviados, int indice)
    {
        if (indice >= declarados.Length) return null;
        int posicao = PosicaoDe(enviados, declarados[indice]);
        return posicao < 0 ? null : $"{parte}[{posicao}]{caminho[fim..]}";
    }

    private static int PosicaoDe(IReadOnlyList<string> enviados, string codigo)
    {
        for (int i = 0; i < enviados.Count; i++)
            if (string.Equals(enviados[i], codigo, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static bool LerPosicao(string caminho, string inicio, out int posicao, out int fim)
    {
        posicao = 0;
        fim = 0;
        if (!caminho.StartsWith(inicio, StringComparison.Ordinal)) return false;
        int fecha = caminho.IndexOf(']', inicio.Length);
        if (fecha < 0 || !int.TryParse(caminho.AsSpan(inicio.Length, fecha - inicio.Length), NumberStyles.None, CultureInfo.InvariantCulture, out posicao)) return false;
        fim = fecha + 1;
        return true;
    }
}
