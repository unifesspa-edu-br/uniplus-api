namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Escreve um arquivo de anexo do resultado como documento de tabelas: uma seção, com uma tabela, para cada curso. Mudar um texto ou uma
/// coluna exige aumentar <see cref="VersaoDoModeloDoDocumento"/>.
/// </summary>
public static class TabelasDoResultado
{
    private const string NaoSeAplica = "Não se aplica";
    private const string NenhumaInscricao = "Nenhuma inscrição";

    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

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

    private static Coluna<LinhaDaClassificacao>[] ColunasDaClassificacao(FormaDoNomePublico formaDoNome, int casasDaNota) =>
    [
        new("Posição", static linha => linha.Posicao?.ToString(Portugues) ?? NaoSeAplica),
        new("Número de inscrição", static linha => linha.Pessoa.NumeroInscricao),
        .. ColunaDoNome<LinhaDaClassificacao>(formaDoNome, static linha => linha.Pessoa),
        new("Nota final", linha => linha.NotaFinal is { } nota ? Nota(nota, casasDaNota) : NaoSeAplica),
        new("Modalidade da vaga", static linha => linha.Vaga?.ModalidadeDaVaga ?? NaoSeAplica),
        new("Modalidade utilizada", static linha => linha.Vaga?.ModalidadeUtilizada ?? NaoSeAplica),
        new("Situação", static linha => TextosDaSituacaoNoDocumento.De(linha.Situacao)),
        new("Motivo", static linha => Motivo(linha.Eliminacao)),
    ];

    private static Coluna<LinhaDaListaDeEspera>[] ColunasDaListaDeEspera(FormaDoNomePublico formaDoNome) =>
    [
        new("Modalidade", static linha => linha.Modalidade),
        new("Colocação", static linha => linha.Colocacao.ToString(Portugues)),
        new("Número de inscrição", static linha => linha.Pessoa.NumeroInscricao),
        .. ColunaDoNome<LinhaDaListaDeEspera>(formaDoNome, static linha => linha.Pessoa),
    ];

    private static Coluna<TLinha>[] ColunaDoNome<TLinha>(FormaDoNomePublico formaDoNome, Func<TLinha, IdentificacaoPublica> pessoa) =>
        formaDoNome is SemNome
            ? []
            : [new("Nome", linha => pessoa(linha).Nome ?? throw new ArgumentException("O nome é publicado e falta numa linha do anexo.", nameof(linha)))];

    private static SecaoDoDocumento[] Secoes<TLinha>(string legenda, IReadOnlyList<ParteDoCurso<TLinha>> partes, Coluna<TLinha>[] colunas) =>
        [.. partes.Select(parte => Secao(legenda, parte, colunas))];

    private static SecaoDoDocumento Secao<TLinha>(string legenda, ParteDoCurso<TLinha> parte, Coluna<TLinha>[] colunas)
    {
        string curso = OfertaDeCursoCertameDto.DaCopia(parte.Curso.OfertaCursoOrigemId, parte.Curso.Curso).Nome;
        return new(
            IdentificacaoDoArquivoDoAnexo.ComAParte(curso, parte.Numero, parte.Total),
            [new($"{legenda} {curso}", [.. colunas.Select(static coluna => coluna.Cabecalho)], Linhas(parte.Curso.Linhas, colunas))]);
    }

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
        CausasDaEliminacaoNoCurso noCurso => string.Join("; ", noCurso.Causas),
        _ => throw new ArgumentOutOfRangeException(nameof(eliminacao), eliminacao.GetType().Name, "Explicação de eliminação desconhecida."),
    };

    private sealed record Coluna<TLinha>(string Cabecalho, Func<TLinha, string> Texto);
}
