namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Escreve um arquivo de anexo do resultado como documento de tabelas, com uma seção e uma tabela para cada curso, e o anexo inteiro como
/// planilha, com as mesmas linhas. Mudar um texto ou uma coluna exige aumentar <see cref="VersaoDoModeloDoDocumento"/>.
/// As larguras da planilha, em milímetros, somam no máximo os 277 de uma página A4 deitada com margens de 10.
/// </summary>
public static class TabelasDoResultado
{
    private const string NaoSeAplica = "Não se aplica";
    private const string NenhumaInscricao = "Nenhuma inscrição";
    private const string ColunaDoCurso = "Curso";

    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    internal static IReadOnlyList<ColunaDoArquivoDoResultado> Cabecalhos(
        AnexoDoResultado anexo, FormatoDeDocumento formato, FormaDoNomePublico formaDoNome)
    {
        ArgumentNullException.ThrowIfNull(formaDoNome);
        if (formato is not (FormatoDeDocumento.Pdf or FormatoDeDocumento.Ods))
            throw new ArgumentOutOfRangeException(nameof(formato));

        ColunaDoArquivoDoResultado[] colunas = anexo switch
        {
            AnexoDoResultado.Classificacao => CabecalhosDasColunas(ColunasDaClassificacao(formaDoNome, 0)),
            AnexoDoResultado.ListaDeEspera => CabecalhosDasColunas(ColunasDaListaDeEspera(formaDoNome)),
            _ => throw new ArgumentOutOfRangeException(nameof(anexo)),
        };
        return formato == FormatoDeDocumento.Ods ? [new(ColunaDoCurso, false), .. colunas] : colunas;
    }

    private static ColunaDoArquivoDoResultado[] CabecalhosDasColunas<TLinha>(Coluna<TLinha>[] colunas) =>
        [.. colunas.Select(static coluna => new ColunaDoArquivoDoResultado(coluna.Cabecalho, coluna.IdentificaPessoa))];

    /// <param name="formaDoNome">A mesma com que as linhas foram montadas; sem nome publicado, a coluna não existe.</param>
    /// <param name="casasDaNota">As casas decimais da nota na versão publicada que o cálculo usou.</param>
    /// <exception cref="ArgumentException">Alguma nota tem mais casas que as informadas, ou falta um nome que é publicado.</exception>
    public static DocumentoComTabelas Da(
        ArquivoDoAnexo<LinhaDaClassificacao> arquivo, ResultadoNoDocumento resultado, FormaDoNomePublico formaDoNome, int casasDaNota,
        AssinantesDoDocumento assinantes)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(formaDoNome);
        ArgumentOutOfRangeException.ThrowIfNegative(casasDaNota);
        return new(
            IdentificacaoDoArquivoDoAnexo.Da(arquivo, resultado).Titulo,
            OrientacaoDaPagina.Deitada,
            Secoes("Classificação do curso", arquivo.Partes, ColunasDaClassificacao(formaDoNome, casasDaNota)),
            assinantes);
    }

    /// <param name="formaDoNome">A mesma com que as linhas foram montadas; sem nome publicado, a coluna não existe.</param>
    /// <exception cref="ArgumentException">Falta um nome que é publicado.</exception>
    public static DocumentoComTabelas Da(
        ArquivoDoAnexo<LinhaDaListaDeEspera> arquivo, ResultadoNoDocumento resultado, FormaDoNomePublico formaDoNome, AssinantesDoDocumento assinantes)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(formaDoNome);
        return new(
            IdentificacaoDoArquivoDoAnexo.Da(arquivo, resultado).Titulo,
            OrientacaoDaPagina.EmPe,
            Secoes("Lista de espera do curso", arquivo.Partes, ColunasDaListaDeEspera(formaDoNome)),
            assinantes);
    }

    /// <summary>A planilha do Anexo I: as linhas de todos os cursos, na ordem dos PDFs, com o curso na primeira coluna.</summary>
    public static PlanilhaDoResultado Planilha(
        IReadOnlyList<CursoNoAnexo<LinhaDaClassificacao>> cursos, ResultadoNoDocumento resultado, FormaDoNomePublico formaDoNome, int casasDaNota)
    {
        ArgumentNullException.ThrowIfNull(cursos);
        ArgumentNullException.ThrowIfNull(formaDoNome);
        ArgumentOutOfRangeException.ThrowIfNegative(casasDaNota);
        return NaPlanilha(
            IdentificacaoDoArquivoDoAnexo.DaPlanilhaDaClassificacao(resultado).Titulo, TextosDosAnexosDoResultado.Classificacao,
            new(ColunaDoCurso, 50), cursos, ColunasDaClassificacao(formaDoNome, casasDaNota));
    }

    /// <summary>A planilha do Anexo II: as linhas de todos os cursos, na ordem dos PDFs, com o curso na primeira coluna.</summary>
    public static PlanilhaDoResultado Planilha(
        IReadOnlyList<CursoNoAnexo<LinhaDaListaDeEspera>> cursos, ResultadoNoDocumento resultado, FormaDoNomePublico formaDoNome)
    {
        ArgumentNullException.ThrowIfNull(cursos);
        ArgumentNullException.ThrowIfNull(formaDoNome);
        return NaPlanilha(
            IdentificacaoDoArquivoDoAnexo.DaPlanilhaDaListaDeEspera(resultado).Titulo, TextosDosAnexosDoResultado.ListaDeEspera,
            new(ColunaDoCurso, 100), cursos, ColunasDaListaDeEspera(formaDoNome));
    }

    internal static PlanilhaDoResultado NaPlanilha<TLinha>(
        string titulo, string aba, ColunaDaPlanilha doCurso, IReadOnlyList<CursoNoAnexo<TLinha>> cursos, Coluna<TLinha>[] colunas) => new(
        titulo, aba, [doCurso, .. colunas.Select(static coluna => new ColunaDaPlanilha(coluna.Cabecalho, coluna.LarguraNaPlanilha))],
        cursos.SelectMany(curso => ComOCurso(NomeDoCurso(curso), Linhas(curso.Linhas, colunas))));

    private static IEnumerable<IReadOnlyList<string>> ComOCurso(string curso, IReadOnlyList<IReadOnlyList<string>> linhas) =>
        linhas.Select(linha => (IReadOnlyList<string>)[curso, .. linha]);

    private static Coluna<LinhaDaClassificacao>[] ColunasDaClassificacao(FormaDoNomePublico formaDoNome, int casasDaNota) =>
    [
        new("Posição", false, 18, static linha => linha.Posicao?.ToString(Portugues) ?? NaoSeAplica),
        new("Número de inscrição", true, 24, static linha => linha.Pessoa.NumeroInscricao),
        .. ColunaDoNome<LinhaDaClassificacao>(formaDoNome, 45, static linha => linha.Pessoa),
        new("Nota final", false, 18, linha => linha.NotaFinal is { } nota ? Nota(nota, casasDaNota) : NaoSeAplica),
        new("Modalidade da vaga", false, 22, static linha => linha.Vaga?.ModalidadeDaVaga ?? NaoSeAplica),
        new("Modalidade utilizada", false, 22, static linha => linha.Vaga?.ModalidadeUtilizada ?? NaoSeAplica),
        new("Situação", false, 28, static linha => TextosDaSituacaoNoDocumento.De(linha.Situacao)),
        new("Motivo", false, 50, static linha => Motivo(linha.Eliminacao)),
    ];

    private static Coluna<LinhaDaListaDeEspera>[] ColunasDaListaDeEspera(FormaDoNomePublico formaDoNome) =>
    [
        new("Modalidade", false, 35, static linha => linha.Modalidade),
        new("Colocação", false, 25, static linha => linha.Colocacao.ToString(Portugues)),
        new("Número de inscrição", true, 35, static linha => linha.Pessoa.NumeroInscricao),
        .. ColunaDoNome<LinhaDaListaDeEspera>(formaDoNome, 80, static linha => linha.Pessoa),
    ];

    private static Coluna<TLinha>[] ColunaDoNome<TLinha>(
        FormaDoNomePublico formaDoNome, int larguraNaPlanilha, Func<TLinha, IdentificacaoPublica> pessoa) =>
        formaDoNome is SemNome
            ? []
            : [new("Nome", true, larguraNaPlanilha, linha => pessoa(linha).Nome ?? throw new ArgumentException("O nome é publicado e falta numa linha do anexo.", nameof(linha)))];

    private static SecaoDoDocumento[] Secoes<TLinha>(string legenda, IReadOnlyList<ParteDoCurso<TLinha>> partes, Coluna<TLinha>[] colunas) =>
        [.. partes.Select(parte => Secao(legenda, parte, colunas))];

    private static SecaoDoDocumento Secao<TLinha>(string legenda, ParteDoCurso<TLinha> parte, Coluna<TLinha>[] colunas)
    {
        string curso = NomeDoCurso(parte.Curso);
        return new(
            IdentificacaoDoArquivoDoAnexo.ComAParte(curso, parte.Numero, parte.Total),
            [new($"{legenda} {curso}", [.. colunas.Select(static coluna => coluna.Cabecalho)], Linhas(parte.Curso.Linhas, colunas))]);
    }

    private static string NomeDoCurso<TLinha>(CursoNoAnexo<TLinha> curso) =>
        OfertaDeCursoCertameDto.DaCopia(curso.OfertaCursoOrigemId, curso.Curso).Nome;

    private static IReadOnlyList<IReadOnlyList<string>> Linhas<TLinha>(IReadOnlyList<TLinha> linhas, Coluna<TLinha>[] colunas) => linhas.Count > 0
        ? [.. linhas.Select(linha => colunas.Select(coluna => coluna.Texto(linha)).ToArray())]
        : [[NenhumaInscricao, .. Enumerable.Repeat(NaoSeAplica, colunas.Length - 1)]];

    // Nunca arredonda: a nota publicada é a do cálculo, já cortada nas casas do edital.
    private static string Nota(decimal nota, int casas) => decimal.Round(nota, casas) == nota
        ? nota.ToString($"F{casas}", Portugues)
        : throw new ArgumentException($"Há nota do cálculo com mais casas decimais que as {casas} da versão publicada.", nameof(nota));

    private static string Motivo(ExplicacaoDaEliminacao? eliminacao) => eliminacao switch
    {
        null => NaoSeAplica,
        EliminacaoPorParecer { ItensDescumpridos.Count: 0 } parecer => parecer.Motivo,
        EliminacaoPorParecer parecer => $"{parecer.Motivo} (itens do edital: {string.Join("; ", parecer.ItensDescumpridos)})",
        CausasDaEliminacaoNoCurso noCurso => string.Join("; ", noCurso.Causas.Select((causa, indice) =>
            indice == noCurso.Causas.Count - 1 ? causa : causa.TrimEnd('.'))),
        _ => throw new ArgumentOutOfRangeException(nameof(eliminacao), eliminacao.GetType().Name, "Explicação de eliminação desconhecida."),
    };

    internal sealed record Coluna<TLinha>(string Cabecalho, bool IdentificaPessoa, int LarguraNaPlanilha, Func<TLinha, string> Texto);
}
