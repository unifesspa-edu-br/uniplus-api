namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// As regras do conteúdo do modelo de formulário, as mesmas do formulário do processo, aplicadas por
/// <c>Unifesspa.UniPlus.Regras</c>. As recusas acumulam (ADR-0125) na ordem das regras: o cabeçalho, a forma
/// de cada página, item, grupo e termo, o teto de itens e os pressupostos; a estrutura usa as páginas
/// reconhecidas, e o grafo depende de partes bem formadas e do conteúdo inteiro. O teto de itens e a unicidade dos termos contam o pedido inteiro: com parte recusada na
/// leitura, é a leitura que os confere sobre o pedido.
/// </summary>
public static class ConferenciaDoConteudoDoModelo
{
    /// <summary>O caminho do conteúdo no corpo da escrita, onde as recusas dele se apontam.</summary>
    public const string CaminhoDoConteudo = "conteudo";

    /// <summary>As recusas do conteúdo apontam o campo dentro dele, no caminho da escrita.</summary>
    public static IEnumerable<FieldError> NoConteudo(IEnumerable<FieldError> erros) =>
        erros.Select(static e => e.NoCaminhoDe(CaminhoDoConteudo));

    /// <summary>
    /// Confere o conteúdo na forma gravada (<see cref="ConteudoDoModelo.NaFormaGravada"/>), com as recusas
    /// no caminho do conteúdo. As <paramref name="calculados"/> são as dependências de cada derivado por
    /// regra do catálogo, para o grafo. Quando a leitura é parcial, parte do que foi enviado
    /// não está em <paramref name="conteudo"/>: o grafo não é conferido; a estrutura usa as páginas reconhecidas.
    /// </summary>
    public static List<FieldError> Conferir(
        DeclaracaoDoFormulario? declaracao,
        ConteudoDoModelo conteudo,
        DadosCalculadosDoCatalogo calculados,
        LeituraDoConteudoDoModelo leitura,
        IReadOnlySet<string> dadosRecusadosPeloCatalogo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentNullException.ThrowIfNull(calculados);
        ArgumentNullException.ThrowIfNull(leitura);

        return [.. NoConteudo(ConferirNormalizado(declaracao, conteudo, calculados, leitura, dadosRecusadosPeloCatalogo))];
    }

    private static List<FieldError> ConferirNormalizado(
        DeclaracaoDoFormulario? declaracao,
        ConteudoDoModelo conteudo,
        DadosCalculadosDoCatalogo calculados,
        LeituraDoConteudoDoModelo leitura,
        IReadOnlySet<string> dadosRecusadosPeloCatalogo)
    {
        List<FieldError> erros = ConferirPartesNasPosicoes(declaracao, conteudo, leitura);
        bool partesValidas = erros.Count == 0 && leitura.PorInteiro;
        erros.AddRange(declaracao is { ServeAFaseDeInscricao: true }
            ? ConferenciaDosDadosCalculadosNaInscricao.Conferir(conteudo, calculados) : []);
        List<FieldError> estrutura = [.. NasPosicoesDosItens(ConferirEstruturaPelaDeclaracao(declaracao ?? new DeclaracaoDoFormulario(true, false), conteudo, leitura), leitura)];
        erros.AddRange(estrutura);
        if (partesValidas && estrutura.Count == 0 && declaracao is not null
            && ConferirGrafo(conteudo, calculados, dadosRecusadosPeloCatalogo) is { } recusa)
        {
            erros.Add(recusa);
        }
        return erros;
    }

    private static List<FieldError> ConferirPartesNasPosicoes(
        DeclaracaoDoFormulario? declaracao, ConteudoDoModelo conteudo, LeituraDoConteudoDoModelo leitura)
    {
        ListaDaEntrada paginas = new("paginas", leitura.PosicoesDasPaginasLidas);
        IEnumerable<FieldError> partes = ConferirPartesDoConteudo(declaracao, conteudo, leitura);
        return [.. NasPosicoesDaEntrada(paginas, partes)];
    }

    private static List<FieldError> ConferirPartesDoConteudo(
        DeclaracaoDoFormulario? declaracao, ConteudoDoModelo conteudo, LeituraDoConteudoDoModelo leitura) =>
    [
        .. NasPosicoesDosItens(conteudo.TextosNaoGravaveis(), leitura),
        .. FormaDoCabecalho.ValidarTitulo(conteudo.Titulo),
        .. ConferirFormaDasPaginas(conteudo),
        .. ConferirCamposEGrupos(declaracao, conteudo, leitura),
        .. ConferirFormaDosTermos(conteudo, leitura.PorInteiro),
        .. ConferirPressupostos(declaracao, conteudo),
        .. FormatoDosCodigosDoConteudo.Conferir(conteudo),
    ];

    // Traduz itens apenas nas fontes que numeram os itens lidos.
    private static IEnumerable<FieldError> NasPosicoesDosItens(IEnumerable<FieldError> erros, LeituraDoConteudoDoModelo leitura) =>
        NasPosicoesDaEntrada(new ListaDaEntrada("itens", leitura.PosicoesDosItensLidos), erros);

    private static IEnumerable<FieldError> NasPosicoesDaEntrada(ListaDaEntrada lista, IEnumerable<FieldError> erros) =>
        erros.Select(e => e.Field is { } campo ? e with { Field = lista.NaPosicaoDaEntrada(campo) ?? campo } : e);

    private static IEnumerable<FieldError> ConferirFormaDasPaginas(ConteudoDoModelo conteudo) =>
        conteudo.Paginas.SelectMany((pagina, i) => NoCaminho(
            FormaDaPagina.Conferir(pagina.Codigo, pagina.Ordem, pagina.Tipo, pagina.Titulo, pagina.Descricao, pagina.Aviso, pagina.Exibicao is not null),
            $"paginas[{i}]"));

    /// <summary>
    /// O teto de itens só é conferido com o conteúdo por inteiro: com parte recusada na leitura, a leitura o confere
    /// sobre o pedido, e os itens e campos recusados não estão aqui.
    /// </summary>
    private static List<FieldError> ConferirCamposEGrupos(DeclaracaoDoFormulario? declaracao, ConteudoDoModelo conteudo, LeituraDoConteudoDoModelo leitura)
    {
        List<FieldError> excesso = leitura.PorInteiro
            ? FormaDoItem.ValidarQuantidade(FormaDoItem.QuantidadeNoTeto(conteudo.Itens.Count, conteudo.Grupos.Select(static g => g.Subitens.Count)))
            : [];
        return excesso.Count > 0
            ? excesso
            :
            [
                .. NasPosicoesDosItens(conteudo.Itens.SelectMany((item, i) => ConferirCampo(item, $"itens[{i}]")), leitura),
                .. Impedimento.ConferirDeclaracao(declaracao, leitura.ImpedimentosDosItens),
                .. conteudo.Grupos.SelectMany((grupo, i) => ConferirGrupo(grupo, $"grupos[{i}]")),
            ];
    }

    /// <summary>
    /// A unicidade dos termos só é conferida com o conteúdo por inteiro: com parte recusada na leitura, a
    /// leitura a confere sobre o pedido, e os termos recusados não estão aqui.
    /// </summary>
    private static IEnumerable<FieldError> ConferirFormaDosTermos(ConteudoDoModelo conteudo, bool conteudoPorInteiro) =>
    [
        .. conteudo.Termos.SelectMany((termo, i) => NoCaminho(FormaDoTermo.ValidarFormaBasica(termo.Codigo, termo.Ordem), $"termos[{i}]")),
        .. conteudoPorInteiro
            ? FormaDoTermo.ConferirUnicidade([.. conteudo.Termos.Select(static t => ((string?, int)?)(t.Codigo, t.Ordem))])
            : [],
    ];

    /// <summary>A forma de um campo do modelo, item ou campo de grupo, no caminho dele.</summary>
    private static IEnumerable<FieldError> ConferirCampo(ItemDoModelo campo, string caminho) =>
        NoCaminho(
            FormaDoItem.Conferir(
                campo.DadoCodigo, campo.Ordem, ApresentacaoLidaDoCampo.De(campo.Apresentacao), campo.Formato, RegrasLidasDoCampo.De(campo.Regras)),
            caminho);

    /// <summary>A forma do grupo, a do candidato como membro quando ele o inclui e a de cada campo do grupo.</summary>
    private static IEnumerable<FieldError> ConferirGrupo(GrupoDoModelo grupo, string caminho)
    {
        return
        [
            .. NoCaminho(
                FormaDoGrupo.Conferir(
                    grupo.Codigo, grupo.Ordem, grupo.Rotulo, grupo.Ocorrencias,
                    [.. grupo.Subitens.Select(static s => ((string?)s.DadoCodigo, s.PaginaCodigo, s.Regras.Impedimento is not null))],
                    grupo.Regras),
                caminho),
            .. ConferirCandidatoComoMembro(grupo.Ocorrencias, grupo.Subitens, caminho),
            .. grupo.Subitens.SelectMany((campo, j) => ConferirCampo(campo, $"{caminho}.subitens[{j}]")),
        ];
    }

    private static IEnumerable<FieldError> ConferirCandidatoComoMembro(
        OcorrenciasDoGrupo ocorrencias, IReadOnlyList<ItemDoModelo> campos, string caminho) =>
        NoCaminho(
            ocorrencias.ConferirCandidatoComoMembro(
                [.. campos.Select(static s => (s.DadoCodigo, s.Regras.Exibicao is not null, s.Regras.Obrigatoriedade, s.Regras.Restricoes))]),
            caminho);

    private static IEnumerable<FieldError> NoCaminho(IEnumerable<FieldError> erros, string caminho) =>
        erros.Select(e => e.NoCaminhoDoItem(caminho));

    /// <summary>
    /// Pressuposto é dado coletado pela inscrição (UNI-REQ-0144): o modelo que serve à fase de inscrição não
    /// tem, e o dado não é pressuposto e item do mesmo modelo.
    /// </summary>
    private static List<FieldError> ConferirPressupostos(DeclaracaoDoFormulario? declaracao, ConteudoDoModelo conteudo) =>
        declaracao is { ServeAFaseDeInscricao: true } && conteudo.Pressupostos.Count > 0
            ? [new("pressupostos", new DomainError(
                ModeloFormularioErrorCodes.PressupostoNaInscricao,
                "O modelo de inscrição não tem pressupostos: nenhum formulário é respondido antes dele."))]
            : ConferirDadosDosPressupostos(conteudo);

    private static List<FieldError> ConferirDadosDosPressupostos(ConteudoDoModelo conteudo)
    {
        HashSet<string> vistos = new(StringComparer.Ordinal);
        HashSet<string> itens = new(conteudo.Campos().Select(static i => i.DadoCodigo), StringComparer.Ordinal);
        List<FieldError> erros = [];
        for (int i = 0; i < conteudo.Pressupostos.Count; i++)
        {
            string dado = conteudo.Pressupostos[i];
            erros.AddRange(ConferirPressuposto(dado, $"pressupostos[{i}]", vistos, itens));
            vistos.Add(dado);
        }

        return erros;
    }

    private static IEnumerable<FieldError> ConferirPressuposto(string dado, string campo, IReadOnlySet<string> vistos, IReadOnlySet<string> itens) =>
        string.IsNullOrWhiteSpace(dado)
            ? [new(campo, new DomainError(ModeloFormularioErrorCodes.PressupostoEmBranco, "O pressuposto nomeia um dado."))]
            : ConferirDadoDoPressuposto(dado, campo, vistos, itens);

    private static IEnumerable<FieldError> ConferirDadoDoPressuposto(string dado, string campo, IReadOnlySet<string> vistos, IReadOnlySet<string> itens)
    {
        if (vistos.Contains(dado))
        {
            yield return PressupostoRepetido(campo);
        }

        if (itens.Contains(dado))
        {
            yield return PressupostoTambemItem(campo);
        }
    }

    private static FieldError PressupostoRepetido(string campo) =>
        new(campo, new DomainError(
            ModeloFormularioErrorCodes.PressupostoRepetido, "O dado aparece mais de uma vez entre os pressupostos."));

    private static FieldError PressupostoTambemItem(string campo) =>
        new(campo, new DomainError(
            ModeloFormularioErrorCodes.PressupostoTambemItem,
            "O dado é item do modelo e não pode ser também pressuposto: ou o formulário o coleta, ou o recebe da inscrição."));

    private static List<FieldError> ConferirEstruturaPelaDeclaracao(
        DeclaracaoDoFormulario declaracao, ConteudoDoModelo conteudo, LeituraDoConteudoDoModelo leitura)
    {
        return
        [
            .. leitura.PaginasDoPedido is { } paginas ? EstruturaFormulario.ValidarPaginasLidas(declaracao, paginas) : [],
            .. ConferirItens(conteudo, leitura),
        ];
    }

    private static IEnumerable<FieldError> ConferirItens(ConteudoDoModelo conteudo, LeituraDoConteudoDoModelo leitura)
    {
        IReadOnlyList<PaginaLidaNaEstrutura> paginasDoPedido = leitura.PaginasDoPedido ?? [];
        PaginaEstrutura[] paginas = [.. conteudo.Paginas.Select((p, i) => (Pagina: p, Pedido: paginasDoPedido[leitura.PosicoesDasPaginasLidas[i]]))
            .Where(static p => p.Pedido.Codigo is not null)
            .Select(static p => new PaginaEstrutura(p.Pedido.Codigo!, p.Pedido.Ordem, p.Pagina.Tipo, p.Pagina.Bloco))];
        ItemEstrutura[] itens = [.. conteudo.Itens.Select(static i => new ItemEstrutura(i.DadoCodigo, i.Ordem, i.PaginaCodigo)),
            .. conteudo.Grupos.Select(static g => new ItemEstrutura(g.Codigo, g.Ordem, g.PaginaCodigo))];
        return EstruturaFormulario.ValidarItens(paginas, leitura.NaoMontadas, itens, true)
            .Select(e => PosicaoDoGrupoNaEstrutura.Traduzir(e, conteudo.Itens.Count));
    }

    /// <summary>
    /// O grafo de coleta pelas regras do formulário: os pressupostos são os dados conhecidos antes dele,
    /// e as derivações, as do catálogo. Depois, as citações dos termos e dos documentos exigidos, que só
    /// podem citar o que o modelo coleta, e o campo opcional que alimenta derivação ou negação.
    /// </summary>
    private static FieldError? ConferirGrafo(ConteudoDoModelo conteudo, DadosCalculadosDoCatalogo calculados, IReadOnlySet<string> dadosRecusadosPeloCatalogo)
    {
        ItemDoGrafo[] itens = [.. conteudo.Itens.Select(ParaGrafo)];
        PaginaDoGrafo[] paginas = [.. conteudo.Paginas.Select(static e => new PaginaDoGrafo(e.Codigo, e.Ordem, e.DadosCitados))];
        GrupoDoGrafo[] grupos = [.. conteudo.Grupos.Select(static g => new GrupoDoGrafo(
            g.Codigo, g.Ordem, g.PaginaCodigo, g.DadosCitados, [.. g.Subitens.OrderBy(static s => s.Ordem).Select(ParaGrafo)]))];
        HashSet<string> conhecidosAntes = new(conteudo.Pressupostos.Concat(calculados.SemDependenciasDeclaradas)
            .Concat(dadosRecusadosPeloCatalogo), StringComparer.Ordinal);
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes = calculados.Dependencias;

        return NoConteudoDoGrafo(GrafoDoFormulario.ValidarColeta(itens, paginas, conhecidosAntes, derivacoes, grupos))
            ?? ConferirCitacoesDosTermosEDosDocumentos(conteudo, GrafoDoFormulario.Dependencias(itens, conhecidosAntes, derivacoes, grupos))
            ?? NoConteudoDoGrafo(ConferirCampoOpcionalQueAlimentaRegra(conteudo, derivacoes));
    }

    private static FieldError? NoConteudoDoGrafo(DomainError? erro) => erro is null ? null : new(string.Empty, erro);

    private static ItemDoGrafo ParaGrafo(ItemDoModelo campo) => new(campo.DadoCodigo, campo.Ordem, campo.PaginaCodigo, campo.DadosCitados);

    private static FieldError? ConferirCitacoesDosTermosEDosDocumentos(ConteudoDoModelo conteudo, DependenciasDoFormulario dependencias) =>
        NoConteudoDoGrafo(conteudo.Termos.Select(t => GrafoDoFormulario.CitacaoInvalidaDoTermo(new TermoDoGrafo(t.Codigo, t.DadosCitados), dependencias))
            .FirstOrDefault(static e => e is not null))
        ?? ConferirCitacoesDosDocumentos(conteudo, dependencias);

    /// <summary>O documento do conjunto padrão cita só o que o modelo coleta, como o termo.</summary>
    private static FieldError? ConferirCitacoesDosDocumentos(ConteudoDoModelo conteudo, DependenciasDoFormulario dependencias)
    {
        foreach ((string caminho, DocumentoExigidoDoModelo documento) in conteudo.Documentos.ComCaminho())
        {
            if (documento.DadosCitados.FirstOrDefault(f => dependencias.Conferir(f, DependenciasDoFormulario.PosicaoDosTermos) is not null) is { } citado)
            {
                return new FieldError($"{caminho}.{CaminhoDaCitacao(documento, citado)}", new DomainError(
                    GrafoFormularioErrorCodes.CitaDadoNaoConhecido,
                    "O documento exigido usa um dado que o modelo não coleta, não calcula e não recebe de outro formulário."));
            }
        }

        return null;
    }

    private static string CaminhoDaCitacao(DocumentoExigidoDoModelo documento, string citado)
    {
        if (documento.Quando is not { } quando || !quando.DadosCitados.Contains(citado))
        {
            return "porOpcao.dadoCodigo";
        }

        (string Dado, int Clausula, int Condicao) posicao = quando.Clausulas
            .SelectMany((clausula, i) => clausula.Condicoes.Select((condicao, j) => (condicao.Dado, Clausula: i, Condicao: j)))
            .First(p => string.Equals(p.Dado, citado, StringComparison.Ordinal));
        return $"quando[{posicao.Clausula}][{posicao.Condicao}].dado";
    }

    private static DomainError? ConferirCampoOpcionalQueAlimentaRegra(
        ConteudoDoModelo conteudo, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        CampoQueAlimentaRegra.Opcionais(
            conteudo.Itens.OrderBy(static i => i.Ordem)
                .Concat(conteudo.Grupos.OrderBy(static g => g.Ordem).SelectMany(static g => g.Subitens.OrderBy(static s => s.Ordem)))
                .Select(static i => (i.DadoCodigo, i.Regras.Obrigatoriedade.Tipo)),
            CampoQueAlimentaRegra.Dados(
                DependenciasCitadas(conteudo, derivacoes), conteudo.CondicoesDasRegras().Select(static c => (c.Dado, c.Operador)),
                conteudo.Itens.Where(static i => i.Regras.Impedimento is not null).Select(static i => i.DadoCodigo))) is [var primeira, ..] ? primeira : null;

    /// <summary>
    /// As dependências dos derivados que as regras do modelo citam, direta ou transitivamente — só elas
    /// alimentam regra no formulário, e não todas as derivações do catálogo.
    /// </summary>
    private static List<string> DependenciasCitadas(ConteudoDoModelo conteudo, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes)
    {
        HashSet<string> expandidos = new(StringComparer.Ordinal);
        Stack<string> pendentes = new(conteudo.DadosCitados());
        List<string> dependencias = [];
        while (pendentes.TryPop(out string? dado))
        {
            foreach (string dependencia in expandidos.Add(dado) ? DependenciasDoDerivado(dado, derivacoes) : [])
            {
                dependencias.Add(dependencia);
                pendentes.Push(dependencia);
            }
        }

        return dependencias;
    }

    private static IReadOnlyCollection<string> DependenciasDoDerivado(string dado, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        derivacoes.TryGetValue(dado, out IReadOnlyCollection<string>? dependencias) ? dependencias : [];
}
