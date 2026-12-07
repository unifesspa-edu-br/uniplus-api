namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDosFormularios
{
    internal static List<FieldError> UnicidadeDosTermos(IEnumerable<TermoDeclarado> termos) =>
        FormaDoTermo.ConferirUnicidade([.. termos.Select(static t => ((string?, int)?)(t.Codigo, t.Ordem))]);

    internal static Result<PlanoDoFormulario> PlanejarDefinicao(
        ConfiguracaoDeclarada configuracao,
        FormularioDeclarado declarado,
        string? titulo,
        IReadOnlyList<PaginaDoFormulario> paginas,
        IReadOnlyList<DadoColetado>? itensDaCriacao,
        CatalogoDosDadosCitados catalogo,
        PosicoesEnviadas posicoes)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(declarado);

        FormularioProcesso? existente = configuracao.Coleta.FormularioDe(declarado.Codigo);
        IReadOnlyList<DadoColetado>? itensIniciais = existente is null && itensDaCriacao is { Count: > 0 } ? itensDaCriacao : null;
        IReadOnlyList<FieldError> recusas = ConferirFormulario(configuracao, declarado, titulo, new PaginasEnviadas(paginas, []), catalogo, posicoes, new(itensIniciais ?? [], new HashSet<string>()));
        if (recusas.Count > 0) return Result<PlanoDoFormulario>.ValidationFailure(recusas);
        Result<FormularioProcesso> criado = FormularioProcesso.Criar(declarado, configuracao.CronogramaLido(), titulo, paginas);
        return criado.IsFailure ? Result<PlanoDoFormulario>.ValidationFailure(criado.Errors)
            : MontarPlano(configuracao, criado.Value!, existente, itensIniciais);
    }

    private static Result<PlanoDoFormulario> MontarPlano(
        ConfiguracaoDeclarada configuracao, FormularioProcesso novo, FormularioProcesso? existente, IReadOnlyList<DadoColetado>? itensIniciais)
        => Result<PlanoDoFormulario>.Success(new PlanoDoFormulario(novo, existente, MudancaDaDefinicao(configuracao, novo, existente, itensIniciais)));

    private static MudancaDaConfiguracao MudancaDaDefinicao(
        ConfiguracaoDeclarada configuracao,
        FormularioProcesso novo,
        FormularioProcesso? existente,
        IReadOnlyList<DadoColetado>? itensIniciais)
    {
        if (existente is not null)
        {
            return new MudancaDaConfiguracao();
        }

        MudancaDaConfiguracao itens = itensIniciais is null ? new MudancaDaConfiguracao() : RegrasDaColeta.PlanejarTroca(configuracao, novo, itensIniciais, []);
        return itens with { Formularios = Troca.Acrescentando([novo]) };
    }

    /// <summary>
    /// A fase do formulário, se informada, está no cronograma; as páginas têm estrutura válida, acomodam
    /// os itens e só citam dados que o formulário conhece antes delas. A lista vem na posição do pedido,
    /// com nulo na página recusada: cada página montada é conferida contra as outras montadas, e o que
    /// conclui algo sobre o formulário inteiro (blocos exigidos e revisão e aceite no fim) só é conferido com todas as páginas.
    /// Os itens são conferidos contra as páginas montadas, adiando os que apontam páginas não montadas. A lista nula é a que o pedido não enviou: as regras das páginas
    /// são cortadas, e a recusa da lista é de quem a leu.
    /// </summary>
    public static IReadOnlyList<FieldError> ConferirFormulario(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, string? titulo, PaginasEnviadas? paginas,
        CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes, ItensDaCriacao itens)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(declarado);

        List<FieldError> recusas = FormaDoCabecalho.ValidarTitulo(titulo);
        recusas.AddRange(RecusasDaFase(configuracao, declarado.FaseId));
        if (paginas is not null)
        {
            recusas.AddRange(RecusasDasPaginas(configuracao, declarado, paginas, itens, catalogo, posicoes));
        }

        return recusas;
    }

    public static IReadOnlyList<FieldError> RecusasDaFase(ConfiguracaoDeclarada configuracao, Guid? faseId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return faseId is { } fase && fase != Guid.Empty && RecusaDaFaseForaDoCronograma(configuracao, fase) is { } recusa
            ? [new("faseId", recusa)] : [];
    }

    /// <summary>Confere as páginas lidas e, quando completas, o conjunto.</summary>
    public static IReadOnlyList<FieldError> RecusasDaEstruturaDasPaginas(
        ConfiguracaoDeclarada configuracao, Guid? faseId, bool obrigatorio, IReadOnlyList<PaginaDoFormulario?> paginas)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(paginas);
        DeclaracaoDoFormulario declaracao = new(configuracao.CronogramaLido().ServeAFaseDeInscricao(faseId), obrigatorio);
        return EstruturaFormulario.ValidarPaginasLidas(declaracao, [.. paginas.Select(static p => p?.Estrutura)]);
    }

    private static List<FieldError> RecusasDasPaginas(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, PaginasEnviadas paginas, ItensDaCriacao itens, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes) =>
        paginas.PorPosicao.Any(static p => p is null)
            ? RecusasDasPaginasParciais(configuracao, declarado, paginas, itens, catalogo, posicoes)
            : RecusasDoFormularioCompleto(configuracao, declarado, [.. paginas.PorPosicao.OfType<PaginaDoFormulario>()], itens, catalogo, posicoes);

    private static List<FieldError> RecusasDasPaginasParciais(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, PaginasEnviadas paginas,
        ItensDaCriacao itens, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        List<FieldError> recusas = [.. RecusasDaEstruturaDasPaginas(configuracao, declarado.FaseId, declarado.Obrigatorio, paginas.PorPosicao)];
        FormularioProcesso proposto = FormularioProcesso.Proposto(declarado, [.. paginas.PorPosicao.OfType<PaginaDoFormulario>()]);
        FormularioProcesso? existente = configuracao.Coleta.FormularioDe(declarado.Codigo);
        IReadOnlyList<FieldError> citacoes = existente is null
            ? RecusasDaCriacao(configuracao, proposto, itens, catalogo, posicoes, paginas.NaoMontadas)
            : ConferenciaDaMudancaDosFormularios.Conferir(configuracao, new MudancaDaConfiguracao(), catalogo,
                GravacaoNoFormulario.DoCabecalho(existente, proposto, posicoes) with { DadosNaoJulgados = itens.Recusados, RegrasNaoDeclaradas = paginas.NaoMontadas });
        recusas.AddRange(RecusasDosItens(configuracao, existente, proposto.Estrutura, itens.Aceitos, posicoes.PaginasNaoMontadas));
        recusas.AddRange(citacoes);
        return recusas;
    }

    private static List<FieldError> RecusasDoFormularioCompleto(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, IReadOnlyList<PaginaDoFormulario> paginas, ItensDaCriacao itens, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        IReadOnlyList<PaginaEstrutura> estrutura = [.. paginas.Select(static e => e.Estrutura)];
        List<FieldError> recusas = [.. EstruturaFormulario.ValidarPaginas(configuracao.Estrutura(declarado), estrutura)];
        FormularioProcesso? existente = configuracao.Coleta.FormularioDe(declarado.Codigo);
        recusas.AddRange(RecusasDosItens(configuracao, existente, estrutura, itens.Aceitos, posicoes.PaginasNaoMontadas));

        recusas.AddRange(existente is null
            ? RecusasDaCriacao(configuracao, FormularioProcesso.Proposto(declarado, paginas), itens, catalogo, posicoes, [])
            : ConferenciaDaMudancaDosFormularios.Conferir(configuracao, new MudancaDaConfiguracao(), catalogo,
                GravacaoNoFormulario.DoCabecalho(existente, FormularioProcesso.Proposto(declarado, paginas), posicoes) with { DadosNaoJulgados = itens.Recusados }));
        return recusas;
    }

    private static IReadOnlyList<FieldError> RecusasDaCriacao(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        ItensDaCriacao itens, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes, IReadOnlyList<RegraNaoDeclarada> naoMontadas)
    {
        IReadOnlyList<FieldError> citacoes = CitacoesDaCriacao(configuracao, formulario, itens, catalogo, posicoes, naoMontadas);
        return RegrasDaColeta.RecusasSemSecao(configuracao, formulario, ColetaEnviada.DosAceitos(itens.Aceitos, [], posicoes), catalogo, citacoes);
    }

    private static IReadOnlyList<FieldError> CitacoesDaCriacao(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        ItensDaCriacao itens, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes, IReadOnlyList<RegraNaoDeclarada> naoMontadas)
    {
        MudancaDaConfiguracao mudanca = new() { Formularios = Troca.Acrescentando([formulario]), Campos = Troca.Acrescentando(itens.Aceitos) };
        return RegrasDaColeta.ConferirCitacoes(configuracao, mudanca, catalogo,
            GravacaoNoFormulario.DaCriacao(formulario, posicoes) with { DadosNaoJulgados = itens.Recusados, RegrasNaoDeclaradas = naoMontadas }, itens.Aceitos, []);
    }

    // Os itens não estão no corpo do formulário; a recusa aponta as páginas e nomeia o item.
    private static IEnumerable<FieldError> RecusasDosItens(
        ConfiguracaoDeclarada configuracao, FormularioProcesso? existente, IReadOnlyList<PaginaEstrutura> estrutura, IReadOnlyList<DadoColetado> itensDaCriacao, PaginasNaoMontadas naoMontadas) =>
        EstruturaFormulario.ValidarItens(
            estrutura, naoMontadas,
            existente is not null ? ItensDoFormulario(configuracao, existente) : CitacoesDosFormularios.ParaEstrutura(itensDaCriacao, []),
            secaoObrigatoria: false)
        .Select(static recusa => recusa with { Field = EstruturaFormulario.CaminhoDasPaginas });

    /// <summary>A fase do formulário, quando informada, é uma das fases do cronograma do processo.</summary>
    internal static DomainError? RecusaDaFaseForaDoCronograma(ConfiguracaoDeclarada configuracao, Guid faseId) =>
        configuracao.Cronograma.CronogramaFases.Any(f => f.Id == faseId)
            ? null
            : new DomainError(FormularioProcessoErrorCodes.FaseForaDoCronograma, "A fase do formulário não está no cronograma do processo.");

    internal static IReadOnlyList<ItemEstrutura> ItensDoFormulario(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario) =>
        CitacoesDosFormularios.ParaEstrutura(configuracao.Coleta.ItensDo(formulario), configuracao.Coleta.GruposDo(formulario));

    internal static Result<MudancaDaConfiguracao> PlanejarRemocao(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(codigo);

        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario)
            return Result<MudancaDaConfiguracao>.Failure(FormularioNaoEncontrado());

        MudancaDaConfiguracao mudanca = MudancaDaRemocao(configuracao, formulario);
        List<FieldError> recusas = [.. ConferenciaDasExigenciasDoFormulario.ConferirRemocao([codigo], ExigenciasDoProcesso(configuracao))];
        recusas.AddRange(ConferenciaDaMudancaDosFormularios.Conferir(configuracao, mudanca, catalogo, GravacaoNoFormulario.DaRemocao(formulario)));
        return recusas.Count > 0
            ? Result<MudancaDaConfiguracao>.ValidationFailure(recusas)
            : Result<MudancaDaConfiguracao>.Success(mudanca);
    }

    private static IEnumerable<ExigenciaDeDocumentoDoFormulario> ExigenciasDoProcesso(ConfiguracaoDeclarada configuracao) =>
        configuracao.Exigencias.DocumentosExigidos
            .Select(ExigenciaDeDocumentoDoFormulario.De);

    private static MudancaDaConfiguracao MudancaDaRemocao(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario) => new()
    {
        Formularios = Troca.Retirando([formulario]),
        Campos = Troca.Retirando(configuracao.Coleta.CamposDo(formulario)),
        GruposColetados = Troca.Retirando(configuracao.Coleta.GruposDo(formulario)),
        TermosExigidos = Troca.Retirando(configuracao.Coleta.TermosDo(formulario)),
    };

    internal static Result<MudancaDaConfiguracao> PlanejarTermos(
        ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo, IReadOnlyList<TermoExigidoFormulario> termos,
        CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        Result conferencia = ConferirTermos(configuracao, codigo, [.. termos.Select(static t => t.Declarado)], catalogo, posicoes, new HashSet<string>(StringComparer.Ordinal), []);
        if (conferencia.IsFailure) return Result<MudancaDaConfiguracao>.ValidationFailure(conferencia.Errors);
        FormularioProcesso formulario = configuracao.Coleta.FormularioDe(codigo)!;
        return Result<MudancaDaConfiguracao>.Success(MudancaDosTermos(configuracao, formulario, termos));
    }

    public static Result ConferirTermos(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo,
        IReadOnlyList<TermoDeclarado> termos, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes, IReadOnlySet<string> dadosNaoJulgados,
        IReadOnlyList<RegraNaoDeclarada> termosNaoDeclarados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(codigo);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(posicoes);
        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario) return Result.Failure(FormularioNaoEncontrado());
        List<FieldError> erros = UnicidadeDosTermos(termos);
        MudancaDaConfiguracao mudanca = new() { TermosExigidos = Troca.Substituindo(configuracao.Coleta.TermosDo(formulario), [.. termos.Select(TermoExigidoFormulario.Proposto)]) };
        erros.AddRange(ConferenciaDaMudancaDosFormularios.Conferir(configuracao, mudanca, catalogo, GravacaoNoFormulario.DosTermos(formulario, posicoes) with { DadosNaoJulgados = dadosNaoJulgados, RegrasNaoDeclaradas = termosNaoDeclarados }));
        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    private static MudancaDaConfiguracao MudancaDosTermos(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<TermoExigidoFormulario> termos)
    {
        MudancaDaConfiguracao mudanca = new() { TermosExigidos = Troca.Substituindo(configuracao.Coleta.TermosDo(formulario), termos) };
        foreach (TermoExigidoFormulario termo in termos)
        {
            termo.VincularFormulario(formulario);
        }

        return mudanca;
    }

    /// <summary>O código do caminho não é de nenhum formulário do processo (remoção, itens e termos).</summary>
    public static DomainError FormularioNaoEncontrado() =>
        new(FormularioProcessoErrorCodes.NaoEncontrado, "O processo não tem o formulário informado.");

    /// <summary>O código do caminho: fora do formato, equivale a formulário inexistente.</summary>
    public static Result<CodigoDoFormulario> CodigoDoCaminho(string codigo)
    {
        Result<CodigoDoFormulario> criado = CodigoDoFormulario.Criar(codigo);
        return criado.IsSuccess ? criado : Result<CodigoDoFormulario>.Failure(FormularioNaoEncontrado());
    }

    /// <summary>O código informado na aplicação de modelo não é de nenhum formulário do processo.</summary>
    public static DomainError FormularioInexistente() =>
        new(
            FormularioProcessoErrorCodes.FormularioInexistente,
            "O processo não tem o formulário informado; defina o formulário antes de aplicar o modelo.");
}
