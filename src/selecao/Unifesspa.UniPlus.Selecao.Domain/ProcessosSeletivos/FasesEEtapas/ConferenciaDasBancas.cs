namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que falta nas bancas declaradas: a banca que julga em 1ª instância cada item recorrido, o recurso que admite instância
/// superior sobre item que se encerra na 1ª, o mínimo de bancas do tipo que exige duas ou mais, a regra de deliberação de cada
/// banca e o mínimo de integrantes que o quórum e os corretores das etapas julgadas pedem. As causas saem na posição da fase
/// ou da etapa que declara a banca, as das fases antes das das etapas.
/// </summary>
public static class ConferenciaDasBancas
{
    private static readonly ItemDaBanca[] ItensDaBanca =
    [
        new("cronograma_banca_de_recursos_sem_candidatos_atendidos",
            "Cronograma: a banca que julga recurso não define candidatos atendidos",
            static (_, cronograma, _, _, _, _) => Veredicto.Recusado(cronograma.RecusasDasDeclaracoes(ExigenciaDeBancaDeRecurso.CodigosDosCandidatosAtendidos))),
        new("cronograma_recurso_com_banca_que_julga",
            "Cronograma: todo recurso tem a banca que o julga em 1ª instância, na fase ou na etapa",
            static (_, cronograma, etapas, _, _, _) => Veredicto.Com(QuemJulgaORecurso.SemBanca(cronograma, etapas), QuemJulgaIndeterminado(cronograma, etapas))),
        new("cronograma_instancia_superior_admitida_pelo_tipo_de_banca",
            "Cronograma: o recurso que admite instância superior não recai sobre item avaliado por tipo de banca que o encerra na 1ª instância",
            static (_, cronograma, etapas, _, _, _) => Veredicto.Com(QuemJulgaORecurso.InstanciaSuperiorNaoAdmitida(cronograma, etapas), QuemJulgaIndeterminado(cronograma, etapas))),
        new("cronograma_instancia_superior_com_banca_da_segunda_instancia",
            "Cronograma: o recurso que admite instância superior tem a banca que o julga em 2ª instância: na fase, a própria fase a prevê; na etapa, ela ou a fase em que acontece",
            static (_, cronograma, etapas, _, _, _) => ConferenciaDaSegundaInstancia.Faltas(cronograma, etapas)),
        new("cronograma_banca_da_segunda_instancia_com_recurso_para_julgar",
            "Cronograma: cada banca que julga o recurso em 2ª instância tem recurso para julgar: na etapa, um recurso da própria etapa que admite instância superior; na fase, o recurso da fase, ou o de uma etapa dela sem banca de 2ª instância própria, que admite instância superior",
            static (_, cronograma, etapas, _, _, _) => ConferenciaDaSegundaInstancia.Sobras(cronograma, etapas)),
        new("cronograma_uma_banca_da_segunda_instancia_por_fase_ou_etapa",
            "Cronograma: cada fase ou etapa tem no máximo uma banca que julga o recurso em 2ª instância",
            static (_, cronograma, etapas, _, _, _) => ConferenciaDaSegundaInstancia.Excessos(cronograma, etapas)),
        new("cronograma_tipo_de_banca_com_o_minimo_de_bancas",
            "Cronograma: o tipo de banca que exige duas ou mais bancas tem ao menos duas para as mesmas modalidades, na fase ou na etapa e, na fase, para as mesmas categorias de documento",
            static (_, cronograma, etapas, _, fases, conferencias) => new Veredicto(ConferirMinimoDeBancasPorTipo(cronograma, etapas, fases, conferencias), FasesEEtapasComBancasRecusadas(cronograma, etapas),
                cronograma.Fases.Any(static fase => fase.Recusas.Any(recusa => CandidatosAtendidosPelasBancas.Codigos.Contains(recusa.Error.Code))))),
        new("cronograma_homologacao_das_inscricoes_com_banca",
            "Cronograma: toda fase que homologa as inscrições tem a banca de homologação das inscrições, nela ou nas etapas dela",
            static (origem, cronograma, etapas, _, _, _) => ExigenciaDasBancasDaHomologacao.BancaDeHomologacaoDasInscricoes(origem, cronograma, etapas)),
        new("cronograma_banca_da_consulta_ao_inep_definida",
            "Cronograma: cada etapa da nota do ENEM tem uma banca de importação das notas do ENEM na etapa ou na fase dela",
            static (_, cronograma, etapas, _, _, _) => BancaDaConsultaDoInep.Conferir(cronograma, etapas)),
        new("cronograma_importacao_externa_com_banca_de_importacao_de_candidatos",
            "Cronograma: o processo que importa candidatos de fora tem a banca de importação de candidatos, em alguma fase ou etapa",
            static (origem, cronograma, etapas, _, _, _) => ExigenciaDasBancasDaHomologacao.BancaDeImportacaoDeCandidatos(origem, cronograma, etapas)),
        new("cronograma_banca_com_regra_de_deliberacao",
            "Cronograma: toda banca declara a regra de deliberação e, se julga recurso por ato individual, a votação do recurso, salvo quando uma só pessoa pode decidi-lo",
            static (_, cronograma, etapas, _, _, _) => Veredicto.Com(ConferirRegrasDeDeliberacao(cronograma, etapas), DeliberacaoIndeterminada(cronograma, etapas))),
        new("cronograma_banca_de_recursos_com_distribuicao_coerente",
            "Cronograma: a banca de recurso em que uma só pessoa decide informa como os recursos chegam aos avaliadores, e o critério de atribuição só aparece nela, sem contrariar o impedimento de quem avaliou",
            static (_, cronograma, etapas, _, _, _) => ConferenciaDaDistribuicaoDosRecursos.NoPainel(cronograma, etapas)),
        new("cronograma_votacao_do_recurso_aceita",
            "Cronograma: nenhum recurso é julgado por unanimidade nem contesta o gabarito, que o sistema ainda não aplica",
            static (_, cronograma, etapas, _, _, _) => Veredicto.Com(VotacaoDoRecursoAindaNaoAceita.Causas(cronograma, etapas), DeliberacaoIndeterminada(cronograma, etapas))),
        new("cronograma_banca_com_o_minimo_de_integrantes",
            "Cronograma: toda banca tem ao menos o mínimo de integrantes que o quórum e os corretores das etapas julgadas exigem",
            static (_, cronograma, etapas, corretores, _, _) => Veredicto.Com(ConferirMinimoDeIntegrantes(cronograma, etapas, corretores), EtapaJulgadaIndeterminada(cronograma, etapas))),
    ];

    /// <summary>
    /// O tipo que exige duas ou mais bancas e tem só uma no lugar, e, na fase, só uma no grupo de candidatos atendidos. As das
    /// fases saem antes das das etapas, cada uma na posição da banca que ficou sozinha.
    /// </summary>
    public static IReadOnlyList<FieldError> ConferirMinimoDeBancasPorTipo(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas,
        ConferenciasDasBancasPorChave? conferenciasDasFases = null, ConferenciasDasBancasPorChave? conferenciasDasEtapas = null)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        return [.. cronograma.Fases.SelectMany((fase, posicao) => FaltasDaFase(fase, posicao, conferenciasDasFases)),
            .. etapas.Etapas.SelectMany((etapa, posicao) => FaltasDaEtapa(etapa, posicao, conferenciasDasEtapas))];
    }

    public static IReadOnlyList<FieldError> ConferirRegrasDeDeliberacao(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(cronograma, etapas);
        QuemPrecisaDeVotacao quem = new(itens, QuemJulgaORecurso.AvaliadorasQueJulgam(itens));

        return [.. DeliberacaoDasBancasDasFases(cronograma, quem), .. DeliberacaoDasBancasDasEtapas(etapas, quem)];
    }

    /// <summary>
    /// Primeiro as bancas comprovadamente abaixo do mínimo, de todas as bancas, e depois as etapas cuja regra de consolidação o
    /// catálogo não confirmou: o mínimo se confere sobre as etapas cuja regra foi lida, e a recusa por regra não resolvida não
    /// esconde uma banca que já se sabe insuficiente. A banca sem regra de deliberação não entra: a recusa dela é outra.
    /// </summary>
    public static IReadOnlyList<FieldError> ConferirMinimoDeIntegrantes(
        CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, CorretoresDasEtapas corretores)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(corretores);

        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(cronograma, etapas);
        BancaJulgadora[] bancas = [.. BancasDasFases(cronograma, itens), .. BancasDasEtapas(etapas, itens)];

        return [.. bancas.Select(banca => AbaixoDoMinimo(banca, corretores)).OfType<FieldError>(), .. RegrasNaoResolvidas(bancas, corretores)];
    }

    public static IReadOnlyList<ItemConformidade> Itens(
        OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, CorretoresDasEtapas corretores,
        ConferenciasDasBancasPorChave? conferenciasDasFases = null, ConferenciasDasBancasPorChave? conferenciasDasEtapas = null) =>
        [.. ItensDaBanca.Select(item => item.Projetar(origem, cronograma, etapas, corretores, conferenciasDasFases, conferenciasDasEtapas))];

    internal static DomainError RegraDeDeliberacaoAusente(string citacaoDaBanca, string onde) =>
        new(BancaErrorCodes.RegraDeDeliberacaoObrigatoria, $"A banca '{citacaoDaBanca}' da {onde} não declara a regra de deliberação.");

    internal static DomainError VotacaoDoRecursoAusente(BancaDeclarada banca, string onde, string comoJulga) =>
        new(
            BancaErrorCodes.RegraDeDeliberacaoObrigatoria,
            $"A banca '{banca.Citacao}' da {onde} decide por ato individual e julga recurso {comoJulga}, mas não declara a votação do recurso. Declare o quórum, o critério e o encerramento usados no julgamento do recurso.");

    internal static string PeloPapel(BancaDeclarada banca) => $"com o papel '{banca.Tipo.Papel.Rotulo()}'";

    internal const string PorTerAvaliado = "por ter avaliado o item recorrido, sem banca dedicada no lugar";

    // Quem julga o recurso sai da lista das bancas da fase e da etapa, da lista dos recursos e dos procedimentos e dos tipos de
    // decisão: com parte recusada em alguma delas, a banca que julga pode ser outra, e o item fica pendente em vez de aprovado
    // por omissão.
    private static IReadOnlyList<FaseOuEtapaCitada> QuemJulgaIndeterminado(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
    [
        .. FasesEEtapasComBancasRecusadas(cronograma, etapas),
        .. EtapaJulgadaIndeterminada(cronograma, etapas),
        .. QuemJulgaORecurso.Itens(cronograma, etapas).Where(static item => item.Indeterminado)
            .SelectMany(item => PartesDoItem(item, cronograma, etapas)),
    ];

    private static IReadOnlyList<FaseOuEtapaCitada> PartesDoItem(QuemJulgaORecurso.ItemJulgado item, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        item.Recurso is RecursoNaFase fase ? JulgadorasIndeterminadas.DoRecursoDaFase(fase.Fase, etapas, item.Procedimento)
        : JulgadorasIndeterminadas.DoRecursoDaEtapa(cronograma, item.Recurso.Etapa!.Etapa);

    internal static IReadOnlyList<FaseOuEtapaCitada> FasesEEtapasComBancasRecusadas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
    [
        .. FaseOuEtapaRecusadaNaLeitura(cronograma, etapas),
        .. cronograma.FasesComParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas),
        .. etapas.EtapasComParteRecusadaEm(EtapaDeclarada.ListaDasBancas),
    ];

    internal static IReadOnlyList<FaseOuEtapaCitada> DeliberacaoIndeterminada(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
    [
        .. FasesEEtapasComBancasRecusadas(cronograma, etapas),
        .. QuemJulgaORecurso.Itens(cronograma, etapas).Where(static item => item.Indeterminado && (item.Avaliadoras.Count > 0 || item.Decisao.DedicadasQueJulgam.Any(static banca => banca.SemVotacaoDoRecurso)))
            .SelectMany(item => PartesDoItem(item, cronograma, etapas)),
    ];

    private static IEnumerable<FieldError> FaltasDaFase(FaseDeclarada fase, int posicao, ConferenciasDasBancasPorChave? conferencias)
    {
        if (fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas))
        {
            return [];
        }

        return MinimoDeBancasPorTipo.Faltas(fase.Bancas.Declaradas, fase.Bancas.Grupos, conferencias).Select(falta => CronogramaDoProcesso.NaFase(
            posicao, $"{FaseDeclarada.ListaDasBancasRequeridas}[{falta.Banca.Posicao}]", MinimoDeBancasPorTipo.Recusa(falta, $"fase {fase.Citacao}", true)));
    }

    private static IEnumerable<FieldError> FaltasDaEtapa(EtapaDeclarada etapa, int posicao, ConferenciasDasBancasPorChave? conferencias)
    {
        if (etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas))
        {
            return [];
        }

        return MinimoDeBancasPorTipo.Faltas(etapa.Bancas.Declaradas, etapa.Bancas.Grupos, conferencias).Select(falta => EtapasDoProcesso.NaEtapa(
            posicao, $"{EtapaDeclarada.ListaDasBancas}[{falta.Banca.Posicao}]", MinimoDeBancasPorTipo.Recusa(falta, EtapaNaPosicao(posicao), false)));
    }

    internal static IReadOnlyList<FaseOuEtapaCitada> FaseOuEtapaRecusadaNaLeitura(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        [.. cronograma.FasesRecusadasPelaLeitura, .. etapas.EtapasRecusadasPelaLeitura];

    private static IReadOnlyList<FaseOuEtapaCitada> EtapaJulgadaIndeterminada(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        [.. etapas.Etapas.SelectMany(etapa => JulgadorasIndeterminadas.DoRecursoDaEtapa(cronograma, etapa))];

    private static IEnumerable<FieldError> DeliberacaoDasBancasDasFases(CronogramaDoProcesso cronograma, QuemPrecisaDeVotacao quem) =>
        cronograma.Fases.SelectMany((fase, posicao) => fase.Bancas.Declaradas
            .Select(banca => (Banca: banca, Causa: CausaDaDeliberacao(banca, $"fase {fase.Citacao}", quem)))
            .Where(static par => par.Causa is not null)
            .Select(par => CronogramaDoProcesso.NaFase(posicao, $"{FaseDeclarada.ListaDasBancasRequeridas}[{par.Banca.Posicao}]", par.Causa!)));

    private static IEnumerable<FieldError> DeliberacaoDasBancasDasEtapas(EtapasDoProcesso etapas, QuemPrecisaDeVotacao quem) =>
        etapas.Etapas.SelectMany((etapa, posicao) => etapa.Bancas.Declaradas
            .Select(banca => (Banca: banca, Causa: CausaDaDeliberacao(banca, EtapaNaPosicao(posicao), quem)))
            .Where(static par => par.Causa is not null)
            .Select(par => EtapasDoProcesso.NaEtapa(posicao, $"{EtapaDeclarada.ListaDasBancas}[{par.Banca.Posicao}]", par.Causa!)));

    // A regra ausente vem antes: sem regra não há modo de deliberação a conferir. A votação do recurso é exigida da banca com papel
    // que julga recurso e da que o julga por ter avaliado o item, sem banca dedicada no lugar. A dedicada à 1ª instância é
    // dispensada quando toda decisão que julga foi tomada por ato individual.
    private static DomainError? CausaDaDeliberacao(BancaDeclarada banca, string onde, QuemPrecisaDeVotacao quem) => banca switch
    {
        { Regra: null } => RegraDeDeliberacaoAusente(banca.Citacao, onde),
        { SemVotacaoDoRecurso: false } => null,
        { Tipo.JulgaRecurso: true } => VotacaoDaBancaDeRecursos.Da(banca, quem.Itens) == VotacaoDaBancaDeRecursos.Situacao.Exigida
            ? VotacaoDoRecursoAusente(banca, onde, PeloPapel(banca))
            : null,
        _ => quem.AvaliadorasQueJulgam.Contains(banca) ? VotacaoDoRecursoAusente(banca, onde, PorTerAvaliado) : null,
    };

    internal static string EtapaNaPosicao(int posicao) => $"etapa na posição {posicao + 1}";

    private static IEnumerable<BancaJulgadora> BancasDasFases(CronogramaDoProcesso cronograma, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        cronograma.Fases.SelectMany((fase, posicao) => fase.Bancas.Declaradas
            .Where(static banca => banca.Regra is not null)
            .Select(banca => new BancaJulgadora(
                erro => CronogramaDoProcesso.NaFase(posicao, $"{FaseDeclarada.ListaDasBancasRequeridas}[{banca.Posicao}]", erro),
                banca.Citacao,
                $"fase {fase.Citacao}",
                banca.Regra!,
                banca.Tipo.JulgaAPrimeiraInstancia ? QuemJulgaORecurso.EtapasJulgadasPelaFase(itens, fase) : [])));

    // A banca da etapa dedicada à 1ª instância julga a etapa sempre; a que avaliou o item a julga quando se sabe que o recurso
    // da própria etapa recai sobre ela, sem banca dedicada no lugar. A banca de 2ª instância não julga etapa: é conferida só
    // pelo quórum, na fase e na etapa. O recurso da fase não acrescenta etapa julgada: ela segue conferida pelo quórum.
    private static IEnumerable<BancaJulgadora> BancasDasEtapas(EtapasDoProcesso etapas, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens)
    {
        IReadOnlySet<BancaDeclarada> avaliadorasDaEtapa = QuemJulgaORecurso.AvaliadorasQueJulgam(itens.Where(static item => item.Recurso.Etapa is not null));

        return etapas.Etapas.SelectMany((etapa, posicao) => etapa.Bancas.Declaradas
            .Where(static banca => banca.Regra is not null)
            .Select(banca => new BancaJulgadora(
                erro => EtapasDoProcesso.NaEtapa(posicao, $"{EtapaDeclarada.ListaDasBancas}[{banca.Posicao}]", erro),
                banca.Citacao,
                EtapaNaPosicao(posicao),
                banca.Regra!,
                banca.Tipo.JulgaAPrimeiraInstancia || avaliadorasDaEtapa.Contains(banca) ? [new EtapaJulgada(etapa, posicao)] : [])));
    }

    private static IEnumerable<FieldError> RegrasNaoResolvidas(BancaJulgadora[] bancas, CorretoresDasEtapas corretores) =>
        bancas.SelectMany(banca => banca.Julgadas
            .Where(julgada => !corretores.RegraResolvida(julgada.Etapa.RegraConsolidacao))
            .Select(julgada => banca.Localiza(MinimoDeIntegrantes.NaoResolvida(banca.Citacao, banca.Onde, julgada.Posicao))));

    private static FieldError? AbaixoDoMinimo(BancaJulgadora banca, CorretoresDasEtapas corretores)
    {
        int minimo = MinimoDeIntegrantes.Exigido(
            banca.Regra,
            banca.Julgadas.Where(julgada => corretores.RegraResolvida(julgada.Etapa.RegraConsolidacao)).Select(julgada => corretores.EmCampoDaRegra(julgada.Etapa.RegraConsolidacao)));

        int integrantes = banca.Regra.Integrantes ?? banca.Regra.FaixaDeIntegrantes!.Minimo;
        return integrantes >= minimo
            ? null
            : banca.Localiza(MinimoDeIntegrantes.AbaixoDoMinimo(banca.Citacao, banca.Onde, integrantes, minimo));
    }

    /// <summary>Os itens recorridos e as bancas que os julgam por tê-los avaliado: o que decide de quem se exige a votação do recurso.</summary>
    private sealed record QuemPrecisaDeVotacao(IReadOnlyList<QuemJulgaORecurso.ItemJulgado> Itens, IReadOnlySet<BancaDeclarada> AvaliadorasQueJulgam);

    /// <summary>Um item do painel das bancas e as causas que ele projeta: não conforme quando houver causa ou parte recusada, mesmo sem causa.</summary>
    private sealed record ItemDaBanca(
        string Codigo,
        string Mensagem,
        Func<OrigemCandidatos?, CronogramaDoProcesso, EtapasDoProcesso, CorretoresDasEtapas, ConferenciasDasBancasPorChave?, ConferenciasDasBancasPorChave?, Veredicto> Julgar)
    {
        internal ItemConformidade Projetar(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas,
            CorretoresDasEtapas corretores, ConferenciasDasBancasPorChave? fases, ConferenciasDasBancasPorChave? conferencias)
        {
            Veredicto veredicto = Julgar(origem, cronograma, etapas, corretores, fases, conferencias);
            return veredicto.NoItem(Codigo, DimensaoConformidade.Cronograma, Mensagem);
        }
    }

    /// <summary>Uma banca declarada com regra de deliberação, a citação dela, onde ela está e as etapas que julga.</summary>
    private sealed record BancaJulgadora(
        Func<DomainError, FieldError> Localiza, string Citacao, string Onde, RegraDeDeliberacao Regra, IReadOnlyList<EtapaJulgada> Julgadas);
}
