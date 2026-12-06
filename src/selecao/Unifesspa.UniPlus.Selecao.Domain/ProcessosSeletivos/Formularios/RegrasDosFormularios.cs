namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDosFormularios
{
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
        IReadOnlyList<FieldError> recusas = ConferirFormulario(configuracao, declarado, titulo, paginas, catalogo, posicoes, itensIniciais);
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
    /// conclui algo sobre o formulário inteiro (blocos exigidos, revisão e aceite no fim, itens, exibição
    /// pela posição) só é conferido com todas as páginas. A lista nula é a que o pedido não enviou: as regras das páginas
    /// são cortadas, e a recusa da lista é de quem a leu.
    /// </summary>
    public static IReadOnlyList<FieldError> ConferirFormulario(
        ConfiguracaoDeclarada configuracao,
        FormularioDeclarado declarado,
        string? titulo,
        IReadOnlyList<PaginaDoFormulario?>? paginas,
        CatalogoDosDadosCitados catalogo,
        PosicoesEnviadas posicoes,
        IReadOnlyList<DadoColetado>? itensDaCriacao = null)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(declarado);

        List<FieldError> recusas = FormaDoCabecalho.ValidarTitulo(titulo);
        AcrescentarRecusaDaFase(recusas, configuracao, declarado.FaseId);
        if (paginas is not null)
        {
            recusas.AddRange(RecusasDasPaginas(configuracao, declarado, paginas, itensDaCriacao, catalogo, posicoes));
        }

        return recusas;
    }

    private static void AcrescentarRecusaDaFase(List<FieldError> recusas, ConfiguracaoDeclarada configuracao, Guid? faseId)
    {
        if (faseId is { } fase && fase != Guid.Empty && RecusaDaFaseForaDoCronograma(configuracao, fase) is { } recusa)
        {
            recusas.Add(new("faseId", recusa));
        }
    }

    private static List<FieldError> RecusasDasPaginas(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, IReadOnlyList<PaginaDoFormulario?> paginas, IReadOnlyList<DadoColetado>? itensDaCriacao, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes) =>
        paginas.Any(static p => p is null)
            ? [.. EstruturaFormulario.ValidarCadaPagina(configuracao.Estrutura(declarado), [.. paginas.Select(static p => p?.Estrutura)])]
            : RecusasDoFormularioCompleto(configuracao, declarado, [.. paginas.OfType<PaginaDoFormulario>()], itensDaCriacao, catalogo, posicoes);

    private static List<FieldError> RecusasDoFormularioCompleto(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, IReadOnlyList<PaginaDoFormulario> paginas, IReadOnlyList<DadoColetado>? itensDaCriacao, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        IReadOnlyList<PaginaEstrutura> estrutura = [.. paginas.Select(static e => e.Estrutura)];
        List<FieldError> recusas = [.. EstruturaFormulario.ValidarPaginas(configuracao.Estrutura(declarado), estrutura)];
        FormularioProcesso? existente = configuracao.Coleta.FormularioDe(declarado.Codigo);
        if (recusas.Count == 0)
        {
            recusas.AddRange(RecusasDosItens(configuracao, existente, estrutura, itensDaCriacao));
        }

        recusas.AddRange(existente is null
            ? RecusasDaCriacao(configuracao, FormularioProcesso.Proposto(declarado, paginas), itensDaCriacao ?? [], catalogo, posicoes)
            : ConferenciaDaMudancaDosFormularios.Conferir(configuracao, new MudancaDaConfiguracao(), catalogo,
                GravacaoNoFormulario.DoCabecalho(existente, FormularioProcesso.Proposto(declarado, paginas), posicoes)));
        return recusas;
    }

    private static IReadOnlyList<FieldError> RecusasDaCriacao(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        IReadOnlyList<DadoColetado> itens, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        IReadOnlyList<FieldError> codigos = RegrasDaColeta.RecusasDosCodigosDaColeta(configuracao, formulario, itens, [], catalogo);
        MudancaDaConfiguracao mudanca = new() { Formularios = Troca.Acrescentando([formulario]), Campos = Troca.Acrescentando(itens) };
        IReadOnlyList<FieldError> citacoes = codigos.Count == 0
            ? ConferenciaDaMudancaDosFormularios.Conferir(configuracao, mudanca, catalogo, GravacaoNoFormulario.DaCriacao(formulario, posicoes))
            : codigos;
        return RegrasDaColeta.RecusasSemSecao(configuracao, formulario, itens, [], catalogo, citacoes);
    }

    // Os itens não estão no corpo do formulário; a recusa aponta as páginas e nomeia o item.
    private static IEnumerable<FieldError> RecusasDosItens(
        ConfiguracaoDeclarada configuracao, FormularioProcesso? existente, IReadOnlyList<PaginaEstrutura> estrutura, IReadOnlyList<DadoColetado>? itensDaCriacao) =>
        EstruturaFormulario.ValidarItens(
            estrutura,
            itensDaCriacao is null && existente is not null ? ItensDoFormulario(configuracao, existente) : CitacoesDosFormularios.ParaEstrutura(itensDaCriacao ?? [], []),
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
        {
            return Result<MudancaDaConfiguracao>.Failure(FormularioNaoEncontrado());
        }

        IReadOnlyList<FieldError> comExigencia = ConferenciaDasExigenciasDoFormulario.ConferirRemocao([codigo], ExigenciasDoProcesso(configuracao));
        return comExigencia.Count > 0
            ? Result<MudancaDaConfiguracao>.ValidationFailure(comExigencia)
            : RemocaoSemOrfas(configuracao, formulario, catalogo);
    }

    private static IEnumerable<ExigenciaDeDocumentoDoFormulario> ExigenciasDoProcesso(ConfiguracaoDeclarada configuracao) =>
        configuracao.Exigencias.DocumentosExigidos
            .Select(ExigenciaDeDocumentoDoFormulario.De);

    private static Result<MudancaDaConfiguracao> RemocaoSemOrfas(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, CatalogoDosDadosCitados catalogo) =>
        CitacoesDosFormularios.CitacaoQueFicariaOrfa(configuracao, formulario, [], catalogo) is { } orfa
            ? Result<MudancaDaConfiguracao>.Failure(orfa)
            : Result<MudancaDaConfiguracao>.Success(MudancaDaRemocao(configuracao, formulario));

    private static MudancaDaConfiguracao MudancaDaRemocao(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario) => new()
    {
        Formularios = Troca.Retirando([formulario]),
        Campos = Troca.Retirando(configuracao.Coleta.CamposDo(formulario)),
        GruposColetados = Troca.Retirando(configuracao.Coleta.GruposDo(formulario)),
        TermosExigidos = Troca.Retirando(configuracao.Coleta.TermosDo(formulario)),
    };

    internal static Result<MudancaDaConfiguracao> PlanejarTermos(
        ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo, IReadOnlyList<TermoExigidoFormulario> termos, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(codigo);

        if (configuracao.Coleta.FormularioDe(codigo) is not { } formulario)
        {
            return Result<MudancaDaConfiguracao>.Failure(FormularioNaoEncontrado());
        }

        List<FieldError> erros = RecusasDosTermos(configuracao, formulario, termos, catalogo);
        return erros.Count > 0
            ? Result<MudancaDaConfiguracao>.ValidationFailure(erros)
            : Result<MudancaDaConfiguracao>.Success(MudancaDosTermos(configuracao, formulario, termos));
    }

    private static List<FieldError> RecusasDosTermos(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyList<TermoExigidoFormulario> termos, CatalogoDosDadosCitados catalogo)
    {
        List<FieldError> erros = FormaDoTermo.ConferirUnicidade([.. termos.Select(static t => ((string?, int)?)(t.Codigo, t.Ordem))]);
        IReadOnlyList<FieldError> fase = ConferenciaDaFaseDosDadosCalculados.Conferir(
            ConhecimentoDosDados.Da(configuracao, catalogo), ColetaDoFormulario.DosTermos(formulario.Declarado, termos));
        erros.AddRange(fase);
        DependenciasDoFormulario dependencias = CitacoesDosFormularios.DependenciasDe(configuracao, formulario.Declarado, configuracao.Coleta.ItensDo(formulario), catalogo);
        erros.AddRange(RecusasDaOrdemDosTermos(termos, dependencias, fase));

        return erros;
    }

    private static IEnumerable<FieldError> RecusasDaOrdemDosTermos(
        IReadOnlyList<TermoExigidoFormulario> termos, DependenciasDoFormulario dependencias, IReadOnlyList<FieldError> fase)
    {
        for (int indice = 0; indice < termos.Count; indice++)
        {
            string campo = $"termos[{indice}]";
            HashSet<string?> recusados = ConferenciaDaFaseDosDadosCalculados.DadosRecusados(fase, campo);
            TermoDoGrafo termo = termos[indice].ParaGrafo();
            TermoDoGrafo conferido = new(termo.Codigo, [.. termo.DadosCitados.Where(dado => !recusados.Contains(dado))]);
            if (GrafoDoFormulario.CitacaoInvalidaDoTermo(conferido, dependencias) is { } recusa)
                yield return new FieldError(campo, recusa);
        }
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
