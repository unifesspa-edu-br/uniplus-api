namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class CitacoesDosFormularios
{
    internal static readonly IReadOnlyDictionary<string, string> SemCatalogo = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Monta o grafo de dependência conjunto a partir das dimensões da configuração
    /// que o alimentam — os dados coletados (campo + dado + regras do item), as regras de derivação
    /// (dado derivado + dependências), as exigências (gatilho), as seções com exibição condicional e
    /// os termos com condição — e valida a sua
    /// aciclicidade sobre as quatro classes de aresta juntas. Projeção read-only, sem mutar o
    /// agregado: um ciclo volta como erro nomeado, nunca lança. O congelamento do grafo no envelope e
    /// a recusa de publicação por ciclo são da fatia de determinismo (§7).
    /// </summary>
    public static Result<GrafoDependenciaConjunta> ConstruirGrafoDependencia(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return GrafoDependenciaConjunta.Construir([.. configuracao.Coleta.Itens], configuracao.DerivacoesEfetivas(), configuracao.Exigencias.DocumentosExigidos, configuracao.Coleta.Formularios, configuracao.Coleta.TermosExigidos, configuracao.Coleta.GruposColetados);
    }

    /// <summary>
    /// Trocar os itens de um formulário da inscrição não pode tirar um dado que uma regra de outro
    /// formulário cita, direta ou por um derivado: ela passaria a depender de uma resposta que ninguém
    /// pede. Só a citação que a troca invalida é recusada; a que já era inválida fica para a publicação.
    /// O formulário que não é da inscrição não tem o que deixar órfão.
    /// </summary>
    internal static DomainError? CitacaoQueFicariaOrfa(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, IReadOnlyCollection<DadoColetado> novosItens, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        if (!configuracao.EhDaInscricao(formulario.Declarado))
        {
            return null;
        }

        // Os itens novos ainda não têm o formulário vinculado: valem pelo código.
        HashSet<string> daInscricaoDepois = configuracao.DadosDaInscricaoSem(formulario);
        daInscricaoDepois.UnionWith(novosItens.Select(static f => f.DadoCodigo));
        return CitacoesQueFicariamOrfas(
            configuracao, daInscricaoDepois, outro => [.. configuracao.Coleta.ItensDo(outro)], DependenciasDasDerivacoes(configuracao, catalogo), catalogo).FirstOrDefault();
    }

    /// <summary>
    /// As citações dos formulários que não são da inscrição que uma mudança na inscrição, nos itens deles ou nas
    /// derivações deixaria sem o dado citado: compara cada citação antes e depois e devolve só as
    /// que a mudança invalida.
    /// </summary>
    internal static IEnumerable<DomainError> CitacoesQueFicariamOrfas(
        ConfiguracaoDeclarada configuracao, IReadOnlySet<string> daInscricaoDepois,
        Func<FormularioProcesso, DadoColetado[]> itensDepois, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoesDepois,
        CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        IReadOnlySet<Guid> daInscricao = configuracao.IdsDaInscricao();
        Dictionary<string, IReadOnlyCollection<string>> derivacoesAntes = DependenciasDasDerivacoes(configuracao, catalogo);
        HashSet<string> atuais = ComOsCalculadosCitaveis(configuracao.DadosDaInscricao(), catalogo, derivacoesAntes);
        HashSet<string> depois = ComOsCalculadosCitaveis(daInscricaoDepois, catalogo, derivacoesDepois);
        foreach (FormularioProcesso formulario in configuracao.Coleta.Formularios.Where(f => !daInscricao.Contains(f.Id)))
        {
            foreach (DomainError recusa in CitacoesOrfasDoFormulario(configuracao, formulario, itensDepois(formulario),
                atuais, depois, derivacoesAntes, derivacoesDepois))
                yield return recusa;
        }
    }

    private static IEnumerable<DomainError> CitacoesOrfasDoFormulario(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, DadoColetado[] itens,
        IReadOnlySet<string> atuais, IReadOnlySet<string> daInscricaoDepois,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoesAntes,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoesDepois)
    {
        GrupoColetado[] grupos = [.. configuracao.Coleta.GruposDo(formulario)];
        DependenciasDoFormulario antes = DependenciasDe(configuracao.Coleta.ItensDo(formulario), atuais, derivacoesAntes);
        DependenciasDoFormulario depois = DependenciasDe(itens, daInscricaoDepois, derivacoesDepois);
        return CitacoesInvalidadas(configuracao, formulario, itens, grupos, antes, depois);
    }

    private static IEnumerable<DomainError> CitacoesInvalidadas(
        ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
        DadoColetado[] itens, GrupoColetado[] grupos, DependenciasDoFormulario antes, DependenciasDoFormulario depois)
    {
        foreach ((string dono, long posicao, string citado) in CitacoesDoFormulario(configuracao, formulario, itens, grupos))
        {
            if (antes.Conferir(citado, posicao) is null && depois.Conferir(citado, posicao) is not null)
            {
                yield return ErroDaCitacaoOrfa(citado, dono, formulario.Codigo.Valor);
            }
        }
    }

    /// <summary>
    /// Cada citação das regras do formulário, com quem cita e a posição de onde cita: as dos itens e
    /// dos grupos dados, a exibição das seções e as condições dos termos do formulário.
    /// </summary>
    internal static IEnumerable<(string Dono, long Posicao, string Citado)> CitacoesDoFormulario(
        ConfiguracaoDeclarada configuracao,
        FormularioProcesso formulario, DadoColetado[] itens, GrupoColetado[] grupos) =>
        CitacoesDosCampos(itens, grupos)
            .Concat(formulario.Paginas.SelectMany(secao => CitacoesDaSecao(secao)
                .Select(c => (c.Dono,
                    GrafoDoFormulario.PosicaoDaPagina(
                        secao.ParaGrafo(),
                        formulario.Paginas.Select(static e => e.ParaGrafo()),
                        itens.Select(static i => i.ParaGrafo()),
                        grupos.Select(static g => g.ParaGrafo())),
                    c.Citado))))
            .Concat(configuracao.Coleta.TermosDo(formulario)
                .SelectMany(static termo => CitacoesDoTermo(termo).Select(static c => (c.Dono, DependenciasDoFormulario.PosicaoDosTermos, c.Citado))));

    /// <summary>As citações das regras dos itens e dos grupos, cada uma na posição do item ou do grupo que cita.</summary>
    internal static IEnumerable<(string Dono, long Posicao, string Citado)> CitacoesDosCampos(
        IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos) =>
        itens.SelectMany(static item => item.DadosCitados.Select(c => ($"o item '{item.DadoCodigo}'", (long)item.Ordem, c)))
            .Concat(grupos.SelectMany(static grupo => CitacoesDeFora(grupo).Select(c => ($"o grupo '{grupo.Codigo}'", (long)grupo.Ordem, c))));

    internal static IEnumerable<(string Dono, string Citado)> CitacoesDaSecao(PaginaDoFormulario secao) =>
        secao.DadosCitados.Select(c => ($"a exibição da seção '{secao.Codigo}'", c));

    internal static IEnumerable<(string Dono, string Citado)> CitacoesDoTermo(TermoExigidoFormulario termo) =>
        termo.DadosCitados.Select(c => ($"o termo '{termo.Codigo}'", c));

    /// <summary>
    /// O grafo de coleta de um formulário. As regras de um campo citam campo anterior do mesmo
    /// formulário que não é da inscrição, um dado já coletado pela inscrição, que todo candidato
    /// preenche antes, ou um derivado por regra cujas dependências estão todas entre esses
    /// (UNI-REQ-0144, UNI-REQ-0145).
    /// </summary>
    internal static DomainError? ValidarGrafoDeDados(
        IReadOnlyCollection<PaginaDoFormulario> paginas,
        IReadOnlyList<DadoColetado> dados,
        IReadOnlyList<GrupoColetado> grupos,
        HashSet<string> daInscricao,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        GrafoDoFormulario.ValidarColeta(
            [.. dados.Select(static f => f.ParaGrafo())],
            [.. paginas.Select(static e => e.ParaGrafo())],
            daInscricao,
            derivacoes,
            [.. grupos.Select(static g => g.ParaGrafo())]);

    internal static DomainError ErroDaCitacaoOrfa(string dado, string regra, string formulario) =>
        new(GrafoFormularioErrorCodes.CitaDadoNaoConhecido,
            $"O dado '{dado}', citado por {regra} do formulário de {formulario}, deixaria de ser conhecido por ele.");

    /// <summary>
    /// Os dados que o grupo cita fora dele: os da exibição e da obrigatoriedade do grupo e os que os
    /// campos citam além dos campos do próprio grupo.
    /// </summary>
    internal static IEnumerable<string> CitacoesDeFora(GrupoColetado grupo)
    {
        HashSet<string> doGrupo = new(grupo.Subitens.Select(static s => s.DadoCodigo), StringComparer.Ordinal);
        return grupo.DadosCitados.Concat(grupo.Subitens.SelectMany(static s => s.DadosCitados).Where(c => !doGrupo.Contains(c)))
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>A quantidade que o teto do formulário conta: cada item, cada grupo e cada campo de grupo.</summary>
    internal static int QuantidadeNoTeto(int itens, IEnumerable<GrupoColetado> grupos) =>
        FormaDoItem.QuantidadeNoTeto(itens, grupos.Select(static g => g.Subitens.Count));

    /// <summary>Os itens e os grupos, na forma que a estrutura confere: o grupo ocupa uma posição na ordem dos itens.</summary>
    internal static IReadOnlyList<ItemEstrutura> ParaEstrutura(IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos) =>
        [.. itens.Select(static f => new ItemEstrutura(f.DadoCodigo, f.Ordem, f.PaginaCodigo)), .. grupos.Select(static g => g.ParaEstrutura())];

    /// <summary>
    /// A primeira regra de item ou condição de termo que cita dado que o formulário dela não
    /// conhece. É a mesma conferência da definição, repetida na leitura do edital
    /// congelado. O formulário da inscrição cita só os campos dele; os demais citam também os da inscrição.
    /// </summary>
    public static DomainError? CitacaoInvalidaNosFormularios(
        IEnumerable<FaseCronograma> cronograma, IReadOnlyCollection<FormularioProcesso> formularios,
        IReadOnlyCollection<DadoColetado> dados, IReadOnlyCollection<TermoExigidoFormulario> termos,
        IReadOnlyCollection<ConfiguracaoDerivacaoDado> derivacoes, IReadOnlyCollection<GrupoColetado>? grupos,
        CatalogoDosDadosCitados catalogo)
    {
        ArgumentosObrigatoriosParaConferirCitacoes(cronograma, formularios, dados, termos, derivacoes, catalogo);
        HashSet<CodigoDoFormulario> codigosDaInscricao = [.. FormulariosDaInscricao.De([.. formularios.Select(static f => f.Declarado)], cronograma).Select(static f => f.Codigo)];
        IReadOnlySet<Guid> daInscricao = formularios.Where(f => codigosDaInscricao.Contains(f.Codigo)).Select(static f => f.Id).ToHashSet();
        Dictionary<string, IReadOnlyCollection<string>> dependenciasDasDerivacoes = ConhecimentoDosDados.MapaDeDerivacoes(derivacoes, catalogo.DependenciasDosDerivados);
        IReadOnlyCollection<string> calculados = [.. catalogo.CalculadosSemRespostaNemRegraDoProcesso(dependenciasDasDerivacoes)];
        return formularios.Select(formulario => CitacaoInvalidaDoFormulario(
            formulario, dados, termos, grupos ?? [], daInscricao, dependenciasDasDerivacoes, calculados))
            .FirstOrDefault(static recusa => recusa is not null);
    }

    private static void ArgumentosObrigatoriosParaConferirCitacoes(
        IEnumerable<FaseCronograma> cronograma, IReadOnlyCollection<FormularioProcesso> formularios,
        IReadOnlyCollection<DadoColetado> dados, IReadOnlyCollection<TermoExigidoFormulario> termos,
        IReadOnlyCollection<ConfiguracaoDerivacaoDado> derivacoes, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(formularios);
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(termos);
        ArgumentNullException.ThrowIfNull(derivacoes);
        ArgumentNullException.ThrowIfNull(catalogo);
    }

    private static DomainError? CitacaoInvalidaDoFormulario(
        FormularioProcesso formulario, IReadOnlyCollection<DadoColetado> dados, IReadOnlyCollection<TermoExigidoFormulario> termos,
        IReadOnlyCollection<GrupoColetado> grupos, IReadOnlySet<Guid> daInscricao,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes, IReadOnlyCollection<string> calculados)
    {
        DadoColetado[] itens = [.. dados.Where(f => f.FormularioId == formulario.Id)];
        HashSet<string> citaveisDaInscricao = DadosConhecidosNoFormulario(formulario, dados, daInscricao, calculados);
        return CitacaoInvalida(
            formulario.Paginas,
            itens,
            termos.Where(t => t.FormularioId == formulario.Id),
            grupos.Where(g => g.FormularioId == formulario.Id),
            DependenciasDe(itens, citaveisDaInscricao, derivacoes, grupos.Where(g => g.FormularioId == formulario.Id)));
    }

    private static HashSet<string> DadosConhecidosNoFormulario(
        FormularioProcesso formulario, IReadOnlyCollection<DadoColetado> dados,
        IReadOnlySet<Guid> daInscricao, IReadOnlyCollection<string> calculados)
    {
        HashSet<string> conhecidos = daInscricao.Contains(formulario.Id)
            ? new(StringComparer.Ordinal)
            : PartesDoFormulario.DadosDosFormularios(dados.Where(static f => f.GrupoColetadoId is null), daInscricao);
        conhecidos.UnionWith(calculados);
        return conhecidos;
    }

    /// <summary>A primeira regra de item, de seção, de grupo ou de termo que cita dado que as dependências dadas não alcançam.</summary>
    internal static DomainError? CitacaoInvalida(
        IReadOnlyCollection<PaginaDoFormulario> paginas,
        IEnumerable<DadoColetado> itens,
        IEnumerable<TermoExigidoFormulario> termos,
        IEnumerable<GrupoColetado> grupos,
        DependenciasDoFormulario dependencias) =>
        GrafoDoFormulario.CitacaoInvalida(
            [.. itens.Select(static i => i.ParaGrafo())], [.. paginas.Select(static e => e.ParaGrafo())],
            termos.Select(static t => t.ParaGrafo()), dependencias,
            [.. grupos.Select(static g => g.ParaGrafo())]);

    internal static IEnumerable<FieldError> RecusasDosTermos(
        IReadOnlyList<TermoExigidoFormulario> termos, DependenciasDoFormulario dependencias)
    {
        for (int indice = 0; indice < termos.Count; indice++)
        {
            if (GrafoDoFormulario.CitacaoInvalidaDoTermo(termos[indice].ParaGrafo(), dependencias) is { } recusa)
            {
                yield return new FieldError($"termos[{indice}]", recusa);
            }
        }
    }

    /// <summary>
    /// O que as regras do formulário podem citar: os campos dele, na ordem; os dos formulários da
    /// inscrição, quando ele não é um deles; e os derivados por regra desses.
    /// </summary>
    internal static DependenciasDoFormulario DependenciasDe(
        IEnumerable<DadoColetado> itens,
        IReadOnlySet<string> daInscricao,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes, IEnumerable<GrupoColetado>? grupos = null) =>
        GrafoDoFormulario.Dependencias(itens.Select(static f => f.ParaGrafo()), daInscricao, derivacoes, grupos?.Select(static g => g.ParaGrafo()));

    internal static DependenciasDoFormulario DependenciasDe(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, IEnumerable<DadoColetado> itens, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = DependenciasDasDerivacoes(configuracao, catalogo);
        return DependenciasDe(itens, CitaveisComOsDadosCalculados(configuracao, declarado, catalogo, derivacoes), derivacoes);
    }

    internal static HashSet<string> CitaveisComOsDadosCalculados(
        ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado, CatalogoDosDadosCitados catalogo,
        Dictionary<string, IReadOnlyCollection<string>> derivacoes)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return ComOsCalculadosCitaveis(DadosDaInscricaoCitaveisPor(configuracao, declarado), catalogo, derivacoes);
    }

    private static HashSet<string> ComOsCalculadosCitaveis(
        IEnumerable<string> daInscricao, CatalogoDosDadosCitados catalogo, IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        new(daInscricao.Concat(catalogo.CalculadosSemRespostaNemRegraDoProcesso(derivacoes)), StringComparer.Ordinal);

    private static HashSet<string> DadosDaInscricaoCitaveisPor(ConfiguracaoDeclarada configuracao, FormularioDeclarado declarado) =>
        configuracao.EhDaInscricao(declarado) ? new HashSet<string>(StringComparer.Ordinal) : configuracao.DadosDaInscricao();

    internal static Dictionary<string, IReadOnlyCollection<string>> DependenciasDasDerivacoes(ConfiguracaoDeclarada configuracao, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return ConhecimentoDosDados.MapaDeDerivacoes(configuracao.DerivacoesEfetivas(), catalogo.DependenciasDosDerivados);
    }
}
