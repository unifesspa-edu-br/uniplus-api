namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Coluna = Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado.TabelasDoResultado.Coluna<Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada.LinhaDaListaDaChamada>;

internal static class TabelaDaListaDaChamada
{
    private const string NaoSeAplica = "Não se aplica";
    private const string SemAvaliacao = "Sem avaliação";

    internal static DocumentoComTabelas Montar(ArquivoDoAnexo<LinhaDaListaDaChamada> arquivo, ResultadoNoDocumento resultado,
        FormaDoNomePublico forma, IReadOnlyDictionary<Guid, string> nomes, AssinantesDoDocumento assinantes, TipoDeBanca[] tipos)
    {
        Coluna[] colunas = Colunas(forma, nomes, tipos);
        return new(IdentificacaoDoArquivoDoAnexo.Da(arquivo, resultado).Titulo, OrientacaoDaPagina.Deitada,
            [.. arquivo.Partes.Select(parte => Secao(parte, colunas))], assinantes);
    }

    internal static IReadOnlyList<ColunaDoArquivoDoResultado> Cabecalhos(
        FormatoDeDocumento formato, FormaDoNomePublico forma, TipoDeBanca[] tipos)
    {
        if (formato is not (FormatoDeDocumento.Pdf or FormatoDeDocumento.Ods)) throw new ArgumentOutOfRangeException(nameof(formato));
        ColunaDoArquivoDoResultado[] colunas = [.. Colunas(forma, new Dictionary<Guid, string>(), tipos)
            .Select(static coluna => new ColunaDoArquivoDoResultado(coluna.Cabecalho, coluna.IdentificaPessoa))];
        return formato == FormatoDeDocumento.Ods ? [new("Curso", false), .. colunas] : colunas;
    }

    internal static TipoDeBanca[] Tipos(IEnumerable<LinhaDaListaDaChamada> linhas) =>
        [.. linhas.SelectMany(static linha => linha.Analises).Select(static analise => analise.Banca).Distinct().Order()];

    internal static PlanilhaDoResultado Planilha(IReadOnlyList<CursoNoAnexo<LinhaDaListaDaChamada>> cursos,
        ResultadoNoDocumento resultado, FormaDoNomePublico forma, IReadOnlyDictionary<Guid, string> nomes, TipoDeBanca[] tipos) =>
        TabelasDoResultado.NaPlanilha(IdentificacaoDoArquivoDoAnexo.DaPlanilhaDaHabilitacao(resultado).Titulo,
            TextosDosAnexosDoResultado.TituloDaHabilitacao, new("Curso", 40), cursos, Colunas(forma, nomes, tipos));

    private static Coluna[] Colunas(FormaDoNomePublico forma, IReadOnlyDictionary<Guid, string> nomes, TipoDeBanca[] tipos) =>
    [
        new("Número de inscrição", true, 24, static linha => linha.NumeroDaInscricao),
        .. forma is SemNome ? [] : new[] { new Coluna("Nome", true, 40, linha => forma.NomePublico(nomes.GetValueOrDefault(linha.InscricaoId))!) },
        .. tipos.Select(tipo => new Coluna(NomeDaAnalise(tipo), false, 100 / Math.Max(tipos.Length, 1),
            linha => Situacao(linha.Analises.FirstOrDefault(analise => analise.Banca == tipo)))),
        new("Motivo", false, 36, static linha => Detalhes(linha)),
    ];

    private static string Situacao(AnaliseNaLista? analise) => analise?.Situacao switch
    {
        SituacaoDaAnaliseNaLista.Deferida => "Deferida",
        SituacaoDaAnaliseNaLista.Indeferida => "Indeferida",
        _ => SemAvaliacao,
    };

    private static string Detalhes(LinhaDaListaDaChamada linha)
    {
        string[] textos = [.. linha.Analises.Where(static analise => analise.Situacao == SituacaoDaAnaliseNaLista.Indeferida)
            .GroupBy(static analise => analise.Banca).OrderBy(static banca => banca.Key).SelectMany(TextosDaBanca)];
        return textos.Length == 0 ? NaoSeAplica : string.Join("; ", textos);
    }

    private static IEnumerable<string> TextosDaBanca(IGrouping<TipoDeBanca, AnaliseNaLista> banca) =>
        banca.SelectMany(static analise => analise.Motivos)
            .Select(motivo => $"{NomeDaAnalise(banca.Key)}: {Motivo(motivo)}")
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);

    private static string Motivo(MotivoNaLista motivo)
    {
        string[] itens = [.. motivo.ItensDoEdital.Order(StringComparer.Ordinal)];
        return itens.Length == 0 ? motivo.Descricao : $"{motivo.Descricao} (itens do edital: {string.Join("; ", itens)})";
    }

    private static string NomeDaAnalise(TipoDeBanca tipo)
    {
        const string prefixo = "Banca de ";
        string nome = tipo.Rotulo();
        if (!nome.StartsWith(prefixo, StringComparison.Ordinal)) return nome;
        string analise = nome[prefixo.Length..];
        return char.ToUpperInvariant(analise[0]) + analise[1..];
    }

    private static SecaoDoDocumento Secao(ParteDoCurso<LinhaDaListaDaChamada> parte, Coluna[] colunas)
    {
        string curso = OfertaDeCursoCertameDto.DaCopia(parte.Curso.OfertaCursoOrigemId, parte.Curso.Curso).Nome;
        IReadOnlyList<IReadOnlyList<string>> linhas = [.. parte.Curso.Linhas.Select(linha => colunas.Select(coluna => coluna.Texto(linha)).ToArray())];
        return new(IdentificacaoDoArquivoDoAnexo.ComAParte(curso, parte.Numero, parte.Total),
            [new($"Resultado da habilitação do curso {curso}", [.. colunas.Select(static coluna => coluna.Cabecalho)], linhas)]);
    }
}
