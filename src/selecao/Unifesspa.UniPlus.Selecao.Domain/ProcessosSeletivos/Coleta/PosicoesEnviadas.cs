namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using System.Globalization;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public sealed record OcorrenciaEnviada(string Codigo, int? Ordem, int Indice);

public sealed record PosicoesEnviadas
{
    internal PosicoesEnviadas(
        IReadOnlyList<OcorrenciaEnviada> itens, IReadOnlyList<OcorrenciaEnviada> grupos,
        IReadOnlyList<IReadOnlyList<OcorrenciaEnviada>> subitensPorPosicao,
        IReadOnlyList<OcorrenciaEnviada> paginas, IReadOnlyList<int> termos) : this(itens, grupos, subitensPorPosicao, paginas, termos, PaginasNaoMontadas.Nenhuma) { }

    private PosicoesEnviadas(IReadOnlyList<OcorrenciaEnviada> itens, IReadOnlyList<OcorrenciaEnviada> grupos,
        IReadOnlyList<IReadOnlyList<OcorrenciaEnviada>> subitensPorPosicao, IReadOnlyList<OcorrenciaEnviada> paginas,
        IReadOnlyList<int> termos, PaginasNaoMontadas naoMontadas)
    {
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(subitensPorPosicao);
        ArgumentNullException.ThrowIfNull(paginas);
        ArgumentNullException.ThrowIfNull(termos);
        Itens = Array.AsReadOnly(itens.ToArray());
        Grupos = Array.AsReadOnly(grupos.ToArray());
        SubitensPorPosicao = Array.AsReadOnly(subitensPorPosicao.Select(static campos => (IReadOnlyList<OcorrenciaEnviada>)Array.AsReadOnly(campos.ToArray())).ToArray());
        Paginas = Array.AsReadOnly(paginas.ToArray());
        Termos = Array.AsReadOnly(termos.ToArray());
        PaginasNaoMontadas = naoMontadas;
    }

    public static PosicoesEnviadas DasOcorrencias(IReadOnlyList<OcorrenciaEnviada> itens, IReadOnlyList<OcorrenciaEnviada> grupos,
        IReadOnlyList<IReadOnlyList<OcorrenciaEnviada>> campos) => new(itens, grupos, campos, [], []);

    internal static PosicoesEnviadas Nenhuma => new([], [], [], [], []);

    public static PosicoesEnviadas DasPaginasEnviadas(IReadOnlyList<OcorrenciaEnviada> paginas, PaginasNaoMontadas naoMontadas) =>
        new([], [], [], paginas, [], naoMontadas);

    internal PaginasNaoMontadas PaginasNaoMontadas { get; }

    public static PosicoesEnviadas DosTermosEnviados(IReadOnlyList<TermoDeclarado?> termos) =>
        new([], [], [], [],
            [.. termos.Select((termo, indice) => (termo, indice)).Where(static par => par.termo is not null).OrderBy(static par => par.termo!.Ordem).Select(static par => par.indice)]);

    internal IReadOnlyList<OcorrenciaEnviada> Itens { get; }
    internal IReadOnlyList<OcorrenciaEnviada> Grupos { get; }
    internal IReadOnlyList<IReadOnlyList<OcorrenciaEnviada>> SubitensPorPosicao { get; }
    internal IReadOnlyList<OcorrenciaEnviada> Paginas { get; }
    internal IReadOnlyList<int> Termos { get; }

    internal string? CaminhoEnviado(ColetaDoFormulario coleta, RegraDoFormulario regra)
    {
        ArgumentNullException.ThrowIfNull(coleta);
        ArgumentNullException.ThrowIfNull(regra);
        string caminho = regra.Caminho;
        if (LerPosicao(caminho, "itens[", out int item, out int fim))
            return Traduzir(caminho, fim, "itens", coleta.Itens.Select(static i => (i.DadoCodigo, (int?)i.Ordem)).ToArray(), Itens, item);
        if (LerPosicao(caminho, "paginas[", out _, out fim))
            return PosicaoEnviada(coleta, regra) is int posicao ? $"paginas[{posicao}]{caminho[fim..]}" : null;
        if (LerPosicao(caminho, "termos[", out _, out fim))
            return PosicaoEnviada(coleta, regra) is int posicaoDoTermo ? $"termos[{posicaoDoTermo}]{caminho[fim..]}" : null;
        return CaminhoDoGrupo(coleta, caminho);
    }

    internal string? CampoDaCitacao(ColetaDoFormulario coleta, RegraDoFormulario regra, string posicao)
    {
        string? caminho = CaminhoEnviado(coleta, regra);
        if (caminho is null) return null;
        return CampoNaEntrada(caminho, posicao);
    }

    internal static string CampoNaEntrada(string caminho, string posicao)
    {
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
        int posicao = PosicaoDe(Grupos, coleta.Grupos.Select(static g => (g.Codigo, (int?)g.Ordem)).ToArray(), indice);
        if (posicao < 0) return null;
        string restante = caminho[fim..];
        if (!restante.StartsWith(".subitens[", StringComparison.Ordinal)) return $"grupos[{posicao}]{restante}";
        if (!LerPosicao(restante, ".subitens[", out int subitem, out int fimDoSubitem)
            || posicao >= SubitensPorPosicao.Count) return null;
        IReadOnlyList<OcorrenciaEnviada> enviados = SubitensPorPosicao[posicao];
        string? traduzido = Traduzir(restante, fimDoSubitem, "subitens", grupo.Subitens.Select(static s => (s.DadoCodigo, (int?)s.Ordem)).ToArray(), enviados, subitem);
        return traduzido is null ? null : $"grupos[{posicao}].{traduzido}";
    }

    internal int? PosicaoEnviada(ColetaDoFormulario coleta, RegraDoFormulario regra)
    {
        if (LerPosicao(regra.Caminho, "termos[", out int termo, out _))
            return termo < Termos.Count ? Termos[termo] : null;
        if (!LerPosicao(regra.Caminho, "paginas[", out int pagina, out _)) return null;
        int posicao = PosicaoDe(Paginas, coleta.Secoes.Select(static p => (p.Codigo, (int?)p.Ordem)).ToArray(), pagina);
        return posicao < 0 ? null : posicao;
    }

    private static string? Traduzir(string caminho, int fim, string parte, (string Codigo, int? Ordem)[] declarados, IReadOnlyList<OcorrenciaEnviada> enviados, int indice)
    {
        if (indice >= declarados.Length) return null;
        int posicao = PosicaoDe(enviados, declarados, indice);
        return posicao < 0 ? null : $"{parte}[{posicao}]{caminho[fim..]}";
    }

    internal static int PosicaoDe(IReadOnlyList<OcorrenciaEnviada> enviados, IReadOnlyList<(string Codigo, int? Ordem)> declarados, int indice)
    {
        if (indice < 0 || indice >= declarados.Count) return -1;
        (string Codigo, int? Ordem) codigo = declarados[indice];
        int ocorrencia = declarados.Take(indice).Count(c => c == codigo);
        for (int i = 0; i < enviados.Count; i++)
            if (enviados[i].Codigo == codigo.Codigo && enviados[i].Ordem == codigo.Ordem && ocorrencia-- == 0) return enviados[i].Indice;
        return -1;
    }

    internal IEnumerable<(string Codigo, string? Caminho)> OcorrenciasDosItens(ColetaEnviada coleta) =>
        Caminhos(coleta.Itens.Select(static i => (i.DadoCodigo, (int?)i.Ordem)).ToArray(), Itens, "itens", "dadoCodigo");

    internal IEnumerable<(string Codigo, string? Caminho)> OcorrenciasDosGrupos(ColetaEnviada coleta) =>
        Caminhos(coleta.Grupos.Select(static g => (g.Codigo, g.Ordem)).ToArray(), Grupos, "grupos", "codigo");

    internal IEnumerable<(string Codigo, string? Caminho)> OcorrenciasDosCampos(ColetaEnviada coleta) =>
        OcorrenciasDosItens(coleta).Concat(OcorrenciasDosSubitens(coleta));

    private IEnumerable<(string Codigo, string? Caminho)> OcorrenciasDosSubitens(ColetaEnviada coleta)
    {
        (string Codigo, int? Ordem)[] codigos = coleta.Grupos.Select(static g => (g.Codigo, g.Ordem)).ToArray();
        for (int i = 0; i < codigos.Length; i++)
        {
            int posicao = PosicaoDe(Grupos, codigos, i);
            IReadOnlyList<OcorrenciaEnviada> enviados = posicao >= 0 && posicao < SubitensPorPosicao.Count ? SubitensPorPosicao[posicao] : [];
            string? prefixo = posicao < 0 ? null : $"grupos[{posicao}].subitens";
            foreach ((string Codigo, string? Caminho) campo in Caminhos(coleta.Grupos[i].Campos.Select(static c => (c.DadoCodigo, c.Ordem)).ToArray(), enviados, prefixo, "dadoCodigo"))
                yield return campo;
        }
    }

    private static IEnumerable<(string Codigo, string? Caminho)> Caminhos((string Codigo, int? Ordem)[] codigos, IReadOnlyList<OcorrenciaEnviada> enviados, string? prefixo, string campo)
    {
        for (int i = 0; i < codigos.Length; i++)
        {
            int posicao = PosicaoDe(enviados, codigos, i);
            yield return (codigos[i].Codigo, posicao < 0 || prefixo is null ? null : $"{prefixo}[{posicao}].{campo}");
        }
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
