namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using static Unifesspa.UniPlus.Verificador.Assinaturas.Pdf.LeitorDeValoresDoPdf;

/// <summary>
/// Separa as revisões acrescentadas ao PDF gerado e confere a forma de cada uma. Todo byte acrescentado precisa pertencer a
/// um elemento previsto. Não diz se o conteúdo dos objetos é permitido. No stream de referências, o que sobra depois do fim
/// dos dados compactados, dentro do tamanho que ele declara, é aceito e não é examinado.
/// </summary>
public static class LeitorDasRevisoes
{
    public const int MaiorRevisaoEmBytes = 2 * 1024 * 1024;
    public const int MaiorQuantidadeDeObjetos = 200;

    /// <summary>Lê só o que vem depois do PDF gerado e para na primeira revisão com problema ou além da quantidade esperada.</summary>
    /// <param name="arquivo">O arquivo assinado, que começa com o PDF gerado, já conferido.</param>
    /// <param name="tamanhoDoGerado">Quantos bytes tem o PDF gerado.</param>
    /// <param name="partida">O que o fim do PDF gerado declara.</param>
    /// <param name="assinaturasEsperadas">Quantas pessoas assinam. A leitura para depois de uma revisão a mais que isso.</param>
    public static ResultadoDaLeituraDasRevisoes Ler(
        ReadOnlyMemory<byte> arquivo, int tamanhoDoGerado, EstadoDePartida partida, int assinaturasEsperadas)
    {
        ArgumentNullException.ThrowIfNull(partida);
        ArgumentOutOfRangeException.ThrowIfNegative(tamanhoDoGerado);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tamanhoDoGerado, arquivo.Length);
        ArgumentOutOfRangeException.ThrowIfLessThan(assinaturasEsperadas, 1);
        List<RevisaoDoPdf> revisoes = [];
        try
        {
            return LerTodas(arquivo, tamanhoDoGerado, partida, assinaturasEsperadas, revisoes);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            return ResultadoDaLeituraDasRevisoes.Recusada(
                RecusaDaRevisao.FormatoNaoReconhecido, revisoes.Count + 1, ex.GetType().Name);
        }
    }

    private static ResultadoDaLeituraDasRevisoes LerTodas(
        ReadOnlyMemory<byte> arquivo, int inicio, EstadoDePartida partida, int assinaturasEsperadas, List<RevisaoDoPdf> revisoes)
    {
        while (inicio < arquivo.Length && revisoes.Count <= assinaturasEsperadas)
        {
            RevisaoDoPdf revisao = LerRevisao(arquivo, inicio);
            if (!revisao.CorrespondeAsTabelas(partida))
            {
                return ResultadoDaLeituraDasRevisoes.Recusada(RecusaDaRevisao.AlteracaoAlemDaAssinatura, revisoes.Count + 1);
            }

            revisoes.Add(revisao);
            (partida, inicio) = (revisao.EstadoFinal, revisao.Fim);
        }

        return ResultadoDaLeituraDasRevisoes.Lidas(revisoes);
    }

    /// <summary>Lê a revisão sem passar do maior tamanho dela, ainda que o arquivo continue.</summary>
    /// <remarks>A quebra de linha do fim conta no tamanho e precisa caber inteira, mesmo quando tem dois caracteres.</remarks>
    private static RevisaoDoPdf LerRevisao(ReadOnlyMemory<byte> arquivo, int inicio)
    {
        int limite = Math.Min(arquivo.Length - inicio, MaiorRevisaoEmBytes);
        LeitorDeValoresDoPdf leitor = new(arquivo[..(inicio + limite)], inicio);
        List<ObjetoDoPdf> objetos = LerObjetos(leitor);
        List<TabelaDeReferencias> tabelas = LerTabelas(leitor, objetos);
        int startxref = LerStartxref(leitor, tabelas);
        leitor.PularEspacos();
        Exigir(leitor.EstaNoComecoDaLinha);
        leitor.ExigirBytes("%%EOF"u8);
        int depoisDoEof = leitor.Posicao;
        Exigir(leitor.ConsumirQuebraDeLinha() || depoisDoEof == arquivo.Length);
        Exigir(!arquivo.Span[(leitor.Posicao - 1)..].StartsWith("\r\n"u8));

        return new RevisaoDoPdf(objetos, tabelas, startxref, inicio, depoisDoEof, leitor.Posicao);
    }

    private static int LerStartxref(LeitorDeValoresDoPdf leitor, List<TabelaDeReferencias> tabelas)
    {
        leitor.ExigirPalavra("startxref"u8);
        int startxref = leitor.LerInteiro();
        Exigir(tabelas.Any(tabela => tabela.Posicao == startxref));

        return startxref;
    }

    private static List<ObjetoDoPdf> LerObjetos(LeitorDeValoresDoPdf leitor)
    {
        List<ObjetoDoPdf> objetos = [];
        while (leitor.ProximoEAlgarismo())
        {
            Exigir(objetos.Count < MaiorQuantidadeDeObjetos);
            objetos.Add(LerObjeto(leitor));
        }

        Exigir(objetos.DistinctBy(static objeto => objeto.Numero).Count() == objetos.Count);
        Exigir(!objetos.Any(static objeto => EStreamDoTipo(objeto, "ObjStm")));

        return objetos;
    }

    private static ObjetoDoPdf LerObjeto(LeitorDeValoresDoPdf leitor)
    {
        int inicio = leitor.Posicao;
        int numero = leitor.LerInteiro();
        Exigir(numero > 0 && leitor.LerInteiro() == 0);
        leitor.ExigirPalavra("obj"u8);
        ValorDoPdf valor = leitor.LerValor();
        if (valor is ValorDoPdf.Dicionario dados && leitor.ConsumirPalavra("stream"u8))
        {
            valor = LerStream(leitor, dados);
        }

        leitor.ExigirPalavra("endobj"u8);
        return new ObjetoDoPdf(numero, inicio, valor);
    }

    private static ValorDoPdf.StreamDoPdf LerStream(LeitorDeValoresDoPdf leitor, ValorDoPdf.Dicionario dados)
    {
        Exigir(!dados.Valores.TryGetValue("Type", out ValorDoPdf? tipo) || tipo is ValorDoPdf.Nome);
        Exigir(!dados.Valores.ContainsKey("N") || !dados.Valores.ContainsKey("First"));

        // Sozinho, o retorno de carro não abre o conteúdo: não dá para saber se já faz parte dele.
        Exigir(leitor.ConsumirBytes("\r\n"u8) || leitor.ConsumirBytes("\n"u8));
        ReadOnlyMemory<byte> conteudo = leitor.LerBytes(dados.InteiroObrigatorio("Length"));
        leitor.ConsumirQuebraDeLinha();
        leitor.ExigirBytes("endstream"u8);
        leitor.ExigirEspaco();

        return new ValorDoPdf.StreamDoPdf(dados, conteudo);
    }

    /// <summary>Lê a tabela clássica, se houver, e a de stream, que só pode ser o último objeto; a clássica vem primeiro.</summary>
    private static List<TabelaDeReferencias> LerTabelas(LeitorDeValoresDoPdf leitor, List<ObjetoDoPdf> objetos)
    {
        List<TabelaDeReferencias> tabelas = [];
        int posicao = leitor.Posicao;
        if (leitor.ConsumirPalavra("xref"u8))
        {
            tabelas.Add(TabelaDeReferencias.LerClassica(leitor, posicao));
        }

        Exigir(!objetos.SkipLast(1).Any(static objeto => EStreamDoTipo(objeto, "XRef")));
        if (objetos is [.., { Valor: ValorDoPdf.StreamDoPdf stream } ultimo] && stream.EDoTipo("XRef"))
        {
            tabelas.Add(TabelaDeReferencias.LerStream(stream, ultimo.Inicio));
        }

        return tabelas;
    }

    private static bool EStreamDoTipo(ObjetoDoPdf objeto, string tipo) =>
        objeto.Valor is ValorDoPdf.StreamDoPdf stream && stream.EDoTipo(tipo);
}
