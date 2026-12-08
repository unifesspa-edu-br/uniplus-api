namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Uma página do formulário é uma seção de itens ou um bloco que o sistema monta.</summary>
[DescricaoDoContrato("O que a página do formulário é: uma seção com itens de resposta ou um bloco que o sistema monta.")]
public enum TipoPaginaFormulario
{
    [CodigoDeContrato(
        "SECAO",
        "Seção",
        Descricao = "Página com os itens que o candidato responde.")]
    Secao = 1,

    [CodigoDeContrato(
        "BLOCO",
        "Bloco do sistema",
        Descricao = "Página que o sistema monta a partir da configuração do processo; o bloco diz qual.")]
    Bloco = 2,
}

/// <summary>Os blocos que o sistema monta a partir da configuração do processo.</summary>
[DescricaoDoContrato("Os blocos que o sistema monta no formulário a partir da configuração do processo seletivo.")]
public enum BlocoSistema
{
    [CodigoDeContrato(
        "COMPROVACAO_DOCUMENTAL",
        "Comprovação documental",
        Descricao = "Os documentos que o candidato envia, conforme a exigência de cada situação dele.")]
    ComprovacaoDocumental = 1,

    [CodigoDeContrato(
        "MODALIDADES_CALCULADAS",
        "Modalidades calculadas",
        Descricao = "As modalidades de concorrência em que o candidato se enquadra, calculadas pelas respostas dele.")]
    ModalidadesCalculadas = 2,

    [CodigoDeContrato(
        "REVISAO_E_ACEITE",
        "Revisão e aceite",
        Descricao = "A conferência das respostas e o aceite dos termos, sempre a última página do formulário.")]
    RevisaoEAceite = 3,
}

/// <summary>Uma página, na forma que a estrutura do formulário confere.</summary>
public sealed record PaginaEstrutura(string Codigo, int? Ordem, TipoPaginaFormulario Tipo, BlocoSistema? Bloco);

/// <summary>Um item, na forma que a estrutura do formulário confere: o dado, a ordem e a seção.</summary>
public sealed record ItemEstrutura(string DadoCodigo, int? Ordem, string? PaginaCodigo);

/// <summary>
/// As regras de forma de um formulário, as mesmas no processo e no modelo (ADR-0137): quais blocos
/// a declaração admite e exige, a revisão e aceite por último, e os itens em seções, na ordem delas.
/// </summary>
public static class EstruturaFormulario
{
    /// <summary>Nome da propriedade das páginas nos pedidos que recebem o formulário; muda junto com o nome dela no pedido.</summary>
    public const string CaminhoDasPaginas = "paginas";

    /// <summary>Os blocos que a declaração admite: as modalidades calculadas só fazem sentido no formulário que serve à fase de inscrição.</summary>
    public static IReadOnlySet<BlocoSistema> BlocosAdmitidos(DeclaracaoDoFormulario declaracao) => declaracao.ServeAFaseDeInscricao
        ? new HashSet<BlocoSistema> { BlocoSistema.ComprovacaoDocumental, BlocoSistema.ModalidadesCalculadas, BlocoSistema.RevisaoEAceite }
        : new HashSet<BlocoSistema> { BlocoSistema.ComprovacaoDocumental, BlocoSistema.RevisaoEAceite };

    /// <summary>Os blocos que todo formulário exige, de qualquer declaração: ele termina na revisão e aceite.</summary>
    public static IReadOnlySet<BlocoSistema> BlocosExigidos() =>
        new HashSet<BlocoSistema> { BlocoSistema.RevisaoEAceite };

    /// <summary>
    /// Confere as páginas: código e ordem únicos, seção sem bloco, bloco admitido pela declaração e
    /// não repetido, os blocos exigidos presentes e a revisão e aceite como última página.
    /// </summary>
    public static IReadOnlyList<FieldError> ValidarPaginas(DeclaracaoDoFormulario declaracao, IReadOnlyList<PaginaEstrutura> paginas)
    {
        ArgumentNullException.ThrowIfNull(paginas);

        return ValidarPaginasLidas(declaracao, [.. paginas.Select(static p => p is null ? new PaginaLidaNaEstrutura(null, null, null, null) : new PaginaLidaNaEstrutura(p.Codigo, p.Ordem, p.Tipo, p.Bloco))]);
    }

    /// <summary>Confere os atributos conhecidos de todas as páginas enviadas.</summary>
    public static IReadOnlyList<FieldError> ValidarPaginasLidas(DeclaracaoDoFormulario declaracao, IReadOnlyList<PaginaLidaNaEstrutura> paginas)
    {
        ArgumentNullException.ThrowIfNull(paginas);
        IReadOnlySet<BlocoSistema> admitidos = BlocosAdmitidos(declaracao);
        return [.. ValidarCadaPagina(declaracao, paginas), .. FaltaDoBloco(paginas, admitidos), .. RevisaoForaDoFim(paginas, admitidos)];
    }

    /// <summary>Confere cada página contra as anteriores, preservando as posições enviadas.</summary>
    public static IReadOnlyList<FieldError> ValidarCadaPagina(DeclaracaoDoFormulario declaracao, IReadOnlyList<PaginaLidaNaEstrutura> paginas)
    {
        ArgumentNullException.ThrowIfNull(paginas);
        IReadOnlySet<BlocoSistema> admitidos = BlocosAdmitidos(declaracao);
        return [.. paginas.SelectMany((pagina, i) => ConferirPagina(paginas, i, pagina, admitidos))];
    }

    private static IEnumerable<FieldError> ConferirPagina(
        IReadOnlyList<PaginaLidaNaEstrutura> paginas, int posicao, PaginaLidaNaEstrutura pagina, IReadOnlySet<BlocoSistema> admitidos)
    {
        string campo = $"{CaminhoDasPaginas}[{posicao}]";
        PaginaLidaNaEstrutura[] anteriores = [.. paginas.Take(posicao)];
        FieldError?[] recusas =
        [
            pagina.Codigo is not null && anteriores.Any(a => string.Equals(a.Codigo, pagina.Codigo, StringComparison.Ordinal))
                ? Recusa($"{campo}.codigo", EstruturaFormularioErrorCodes.PaginaCodigoDuplicado, "Existe outra página com o mesmo código no formulário.") : null,
            pagina.Ordem is not null && anteriores.Any(a => a.Ordem == pagina.Ordem)
                ? Recusa($"{campo}.ordem", EstruturaFormularioErrorCodes.PaginaOrdemDuplicada, "Duas páginas do formulário têm a mesma ordem.") : null,
            RecusaDoBloco(pagina, $"{campo}.bloco", anteriores, admitidos),
        ];
        return recusas.OfType<FieldError>();
    }

    private static FieldError? RecusaDoBloco(
        PaginaLidaNaEstrutura pagina, string campo, IEnumerable<PaginaLidaNaEstrutura> anteriores, IReadOnlySet<BlocoSistema> admitidos) =>
        (pagina.Tipo, pagina.Bloco) switch
        {
            (TipoPaginaFormulario.Secao, not null) =>
                Recusa(campo, EstruturaFormularioErrorCodes.SecaoComBloco, "Uma seção não declara bloco de sistema."),
            (TipoPaginaFormulario.Bloco, { } bloco) when admitidos.Contains(bloco) =>
                anteriores.Any(a => a.Tipo == TipoPaginaFormulario.Bloco && a.Bloco == bloco)
                    ? Recusa(campo, EstruturaFormularioErrorCodes.BlocoRepetido, "O bloco aparece mais de uma vez no formulário.") : null,
            (TipoPaginaFormulario.Bloco, _) =>
                Recusa(campo, EstruturaFormularioErrorCodes.BlocoNaoAdmitido, "O bloco não é admitido pelo formulário."),
            _ => null,
        };

    private static IEnumerable<FieldError> FaltaDoBloco(IReadOnlyList<PaginaLidaNaEstrutura> paginas, IReadOnlySet<BlocoSistema> admitidos)
    {
        if (paginas.Any(static p => p.Tipo is null)) yield break;
        HashSet<BlocoSistema> blocos = BlocosConhecidos(paginas, admitidos);
        foreach (BlocoSistema exigido in BlocosExigidos().Where(b => !blocos.Contains(b)).Order())
        {
            yield return Recusa(CaminhoDasPaginas, EstruturaFormularioErrorCodes.BlocoExigidoAusente, $"O formulário precisa do bloco {exigido.Codigo()}.");
        }
    }

    private static IEnumerable<FieldError> RevisaoForaDoFim(IReadOnlyList<PaginaLidaNaEstrutura> paginas, IReadOnlySet<BlocoSistema> admitidos)
    {
        if (!BlocosConhecidos(paginas, admitidos).Contains(BlocoSistema.RevisaoEAceite)) yield break;
        if (paginas.Any(static p => p.Tipo == TipoPaginaFormulario.Bloco && p.Bloco == BlocoSistema.RevisaoEAceite && p.Ordem is null)) yield break;
        if (paginas.Where(static p => p.Ordem is not null).MaxBy(static p => p.Ordem)?.Bloco != BlocoSistema.RevisaoEAceite)
        {
            yield return Recusa(CaminhoDasPaginas, EstruturaFormularioErrorCodes.RevisaoEAceiteForaDoFim, "A revisão e aceite é sempre a última página do formulário.");
        }
    }

    private static HashSet<BlocoSistema> BlocosConhecidos(IReadOnlyList<PaginaLidaNaEstrutura> paginas, IReadOnlySet<BlocoSistema> admitidos) =>
        [.. paginas.Where(static p => p.Tipo == TipoPaginaFormulario.Bloco).Select(static p => p.Bloco).OfType<BlocoSistema>().Where(admitidos.Contains)];

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));

    /// <summary>
    /// Confere os itens contra as páginas: todo item está numa seção do formulário, e a ordem dos
    /// itens acompanha a ordem das seções — um item de seção posterior nunca vem antes. No
    /// rascunho (<paramref name="secaoObrigatoria"/> falso), o item ainda sem seção passa, e só a
    /// seção declarada é conferida; a recusa aponta sempre o índice do item na lista recebida.
    /// </summary>
    public static IReadOnlyList<FieldError> ValidarItens(
        IReadOnlyList<PaginaEstrutura> paginas, PaginasNaoMontadas paginasNaoMontadas, IReadOnlyList<ItemEstrutura> itens, bool secaoObrigatoria)
    {
        ArgumentNullException.ThrowIfNull(paginas);
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(paginasNaoMontadas);

        Dictionary<string, PaginaEstrutura> secoes = paginas
            .Where(static e => e.Tipo == TipoPaginaFormulario.Secao)
            .GroupBy(static e => e.Codigo, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.First(), StringComparer.Ordinal);

        List<FieldError> foraDeSecao = [.. itens.Select((item, i) => RecusaDoItemForaDeSecao(item, i, secoes, paginasNaoMontadas, secaoObrigatoria)).OfType<FieldError>()];
        Dictionary<string, PaginaEstrutura> unicas = secoes.Where(s => paginas.Count(p => p.Codigo == s.Key) == 1 && !paginasNaoMontadas.Codigos.Contains(s.Key))
            .ToDictionary(static s => s.Key, static s => s.Value, StringComparer.Ordinal);
        return [.. foraDeSecao, .. RecusaDaOrdemDosItens(unicas, itens)];
    }

    private static FieldError? RecusaDoItemForaDeSecao(
        ItemEstrutura item, int posicao, Dictionary<string, PaginaEstrutura> secoes, PaginasNaoMontadas naoMontadas, bool secaoObrigatoria) =>
        (item.PaginaCodigo is not { } pagina ? secaoObrigatoria : !secoes.ContainsKey(pagina) && !naoMontadas.AdiaASecao(pagina))
            ? Recusa($"itens[{posicao}].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao,
                $"O {DescricaoDoItem(item.DadoCodigo, posicao)} precisa estar numa seção do formulário; escolha uma seção existente.")
            : null;

    private static string DescricaoDoItem(string codigo, int posicao) => FormaDoItem.CodigoPodeSerRepetidoNaMensagem(codigo)
        ? $"item '{codigo}'" : $"item da posição {posicao + 1}";

    private static List<FieldError> RecusaDaOrdemDosItens(Dictionary<string, PaginaEstrutura> secoes, IReadOnlyList<ItemEstrutura> itens)
    {
        (ItemEstrutura item, int indice)[] emOrdem = itens.Select((item, indice) => (item, indice))
            .Where(x => x.item.Ordem is not null && x.item.PaginaCodigo is { } pagina && secoes.ContainsKey(pagina))
            .OrderBy(static x => x.item.Ordem).ToArray();
        List<FieldError> recusas = [];
        for (int i = 1; i < emOrdem.Length; i++)
        {
            (ItemEstrutura item, int indice) atual = emOrdem[i];
            (ItemEstrutura item, int indice) anterior = emOrdem[i - 1];
            if (secoes[atual.item.PaginaCodigo!].Ordem < secoes[anterior.item.PaginaCodigo!].Ordem)
                recusas.Add(Recusa("itens", EstruturaFormularioErrorCodes.ItemForaDaOrdemDasSecoes,
                    $"O {DescricaoDoItem(atual.item.DadoCodigo, atual.indice)} vem depois do {DescricaoDoItem(anterior.item.DadoCodigo, anterior.indice)}, mas está numa seção anterior. Ajuste a ordem dos itens ou das seções."));
        }
        return recusas;
    }
}

/// <summary>Códigos de erro da estrutura do formulário.</summary>
public static class EstruturaFormularioErrorCodes
{
    public const string PaginaCodigoDuplicado = "EstruturaFormulario.PaginaCodigoDuplicado";
    public const string PaginaOrdemDuplicada = "EstruturaFormulario.PaginaOrdemDuplicada";
    public const string TipoDePaginaObrigatorio = "EstruturaFormulario.TipoDePaginaObrigatorio";
    public const string SecaoComBloco = "EstruturaFormulario.SecaoComBloco";
    public const string BlocoNaoAdmitido = "EstruturaFormulario.BlocoNaoAdmitido";
    public const string BlocoRepetido = "EstruturaFormulario.BlocoRepetido";
    public const string BlocoExigidoAusente = "EstruturaFormulario.BlocoExigidoAusente";
    public const string RevisaoEAceiteForaDoFim = "EstruturaFormulario.RevisaoEAceiteForaDoFim";
    public const string ItemForaDeSecao = "EstruturaFormulario.ItemForaDeSecao";
    public const string ItemForaDaOrdemDasSecoes = "EstruturaFormulario.ItemForaDaOrdemDasSecoes";
    public const string PaginaCodigoInvalido = "EstruturaFormulario.PaginaCodigoInvalido";
    public const string PaginaOrdemInvalida = "EstruturaFormulario.PaginaOrdemInvalida";
    public const string PaginaTituloInvalido = "EstruturaFormulario.PaginaTituloInvalido";
    public const string PaginaTextoTamanho = "EstruturaFormulario.PaginaTextoTamanho";
    public const string ExibicaoForaDeSecao = "EstruturaFormulario.ExibicaoForaDeSecao";
    public const string TituloTamanho = "EstruturaFormulario.TituloTamanho";
    public const string SecaoReservada = "EstruturaFormulario.SecaoReservada";
    public const string SecaoReservadaAlterada = "EstruturaFormulario.SecaoReservadaAlterada";
    public const string DadoBasicoAlterado = "EstruturaFormulario.DadoBasicoAlterado";
}
