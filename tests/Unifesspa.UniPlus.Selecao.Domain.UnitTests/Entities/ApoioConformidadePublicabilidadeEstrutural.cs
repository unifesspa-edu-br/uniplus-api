namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioConformidadePublicabilidadeEstrutural
{
    internal const string FormularioDoRecurso = "RECURSO_IMPORTACAO";

    /// <summary>Só os itens de <see cref="ProcessoSeletivo.AvaliarConformidade"/> que se espera ver vermelhos.</summary>
    internal static void SoEstesItensVermelhos(ProcessoSeletivo processo, params string[] itensVermelhos) =>
        SoEstesItensVermelhos(processo, ContagemDePrazosDeTeste.ComCalendarioVigente, itensVermelhos);

    internal static void SoEstesItensVermelhos(
        ProcessoSeletivo processo, ContextoDeContagemDePrazos contexto, params string[] itensVermelhos) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Com(contexto, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo)).Where(static i => !i.Ok).Select(static i => i.Codigo)
            .Should().BeEquivalentTo(itensVermelhos);

    internal static ItemConformidade Item(ProcessoSeletivo processo, string codigo) =>
        Item(processo.Declaracao(), CadastrosDeTeste.Para(processo), codigo);

    internal static ItemConformidade Item(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros, string codigo) =>
        ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros).Single(item => item.Codigo == codigo);

    internal static EtapaProcesso EtapaDeProvaObjetiva(
        string nome, CaraterEtapa carater, int? ordem, decimal? peso, decimal? notaMinima, string? faseCodigo, bool declararPublico = true)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: nome, Carater: carater, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: ordem, FaseCodigo: faseCodigo),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: peso, NotaMinima: notaMinima, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        if (declararPublico)
        {
            etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        }

        return etapa;
    }

    internal static DadoColetado DadoDeOpcaoDeTeste() => DadoColetadoDeTeste.Coletando("DADO_OPCAO_DE_TESTE", 0)
        .ComRotulo("Dado de opção do processo")
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
        .Construir();

    internal static OpcaoDoDado Opcao(string codigo, int ordem = 0) =>
        OpcaoDoDado.Criar("DADO_OPCAO_DE_TESTE", codigo, $"Opção {codigo}", ordem).Value!;

    internal static AtendimentoEspecializado OfertaComCondicaoPcd() => AtendimentoEspecializado.Criar(
        [CondicaoOfertada.Criar(Guid.CreateVersion7(), AtendimentoEspecializado.CodigoCondicaoPcd, "Pessoa com deficiência")],
        [],
        []).Value!;

    internal static readonly string HashFixo = new('a', 64);

    internal static ReferenciaRegra Regra(string codigo, char semente) =>
        ReferenciaRegra.De(codigo, "v1", new string(semente, 64));

    internal static DadosEdital Dados() => DadosEdital.Criar(
        "001/2026", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)), new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)), Guid.CreateVersion7()).Value!;

    internal static Result<VersaoConfiguracao> Publicar(ProcessoSeletivo processo) =>
        Publicar(processo, ContagemDePrazosDeTeste.ComCalendarioVigente);

    internal static Result<VersaoConfiguracao> Publicar(
        ProcessoSeletivo processo, ContextoDeContagemDePrazos contexto)
    {
        CenarioDeCongelamento cenario = new() { Dados = Dados(), Documento = new DocumentoCongelado("{}"u8.ToArray(), "1.1", "canonical-json/sha256@v1", HashFixo), AtorUsuarioContaId = "teste", Contagem = contexto };
        CadastrosDaConfiguracao padrao = CadastrosDeTeste.Com(contexto, corretores: CorretoresDeTeste.DoProcesso(processo),
            motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo);
        return processo.Publicar(cenario, processo.Declaracao(), padrao);
    }

    internal static ConfiguracaoClassificacao ClassificacaoImportada() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), 'b'),
        RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
    }).Value!;

    internal static ModalidadeSelecionada Modalidade(
        string codigo,
        NaturezaLegalModalidade natureza,
        RegraRemanejamentoModalidade? remanejamento,
        int? quantidadeDeclarada,
        string? acaoQuandoIndeferido = null,
        PredicadoDnf? regra = null) =>
        ModalidadeSelecionada.Criar(
            new ModalidadeNoCadastro
            {
                Id = Guid.CreateVersion7(),
                Codigo = codigo,
                Nome = ModalidadesNoCadastroDeTeste.NomeDe(codigo),
                NaturezaLegal = natureza,
                ComposicaoVagas = natureza == NaturezaLegalModalidade.Ampla ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.DentroDaReservaLegal,
                RegraRemanejamento = remanejamento,
                RegraDeAplicabilidade = regra ?? RegrasDeAplicabilidadeDeTeste.DaNatureza(natureza),
                AcaoQuandoIndeferido = acaoQuandoIndeferido,
                BaseLegal = "base legal",
            },
            quantidadeDeclarada).Value!;

    internal static readonly (string? Codigo, string? Rotulo) GrupoTecnologica = ("TECNOLOGICA", "Tecnológica");

    internal static ConfiguracaoDistribuicaoVagas DistribuicaoAmpla(int vagasOfertadasBase, string? acaoQuandoIndeferido = null) =>
        OfertaAmpla(vagasOfertadasBase, grupoAreaEnem: null, acaoQuandoIndeferido);

    internal static ConfiguracaoDistribuicaoVagas OfertaAmpla(
        int vagasOfertadasBase, (string? Codigo, string? Rotulo)? grupoAreaEnem, string? acaoQuandoIndeferido = null) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = vagasOfertadasBase, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), 'a'), Modalidades = [Modalidade("AC", NaturezaLegalModalidade.Ampla, null, vagasOfertadasBase, acaoQuandoIndeferido)] },
            new DadosDaOfertaNoCadastro { GrupoAreaEnem = grupoAreaEnem, OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    /// <summary>
    /// Os itens vermelhos do checklist, sem os do formulário: os testes que isolam uma razão de
    /// recusa montam processos sem formulário, ou com o formulário mínimo sem a fase de inscrição, e
    /// os itens do formulário ficariam vermelhos por isso — legitimamente, mas fora do que o teste
    /// isola.
    /// </summary>
    internal static IEnumerable<ItemConformidade> VermelhosForaDoFormulario(ProcessoSeletivo processo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Where(static i => !i.Ok && !i.Codigo.StartsWith("formulario_", StringComparison.Ordinal));

    /// <summary>Fase mínima e coerente: não agrupa etapas (dispensável sem prova), produz resultado, não coleta inscrição.</summary>
    internal static FaseCronograma FaseBase(
        bool coletaInscricao = false, bool coletaSolicitacaoIsencao = false, Guid? tipoFaseOrigemId = null,
        bool semUnidadeResponsavel = false, bool comConfirmacaoDoInep = false) => FaseQueHomologa(
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(comConfirmacaoDoInep: comConfirmacaoDoInep), [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()], coletaInscricao, coletaSolicitacaoIsencao, tipoFaseOrigemId, semUnidadeResponsavel);

    /// <summary>A fase que homologa as inscrições de quem importa os candidatos: com o resultado preliminar, a janela de recurso e o definitivo.</summary>
    internal static FaseCronograma FaseBaseDaImportacao(Guid? tipoFaseOrigemId = null, IReadOnlyList<BancaRequerida>? bancas = null, bool comConfirmacaoDoInep = false) => FaseQueHomologa(
        ComConfirmacaoDoInep(HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(formularioCodigo: FormularioDoRecurso), comConfirmacaoDoInep), bancas ?? HomologacaoDasInscricoesDeTeste.BancasDaFaseQueHomologaComRecurso(), tipoFaseOrigemId: tipoFaseOrigemId);

    internal static PublicacoesDaFase ComConfirmacaoDoInep(PublicacoesDaFase publicacoes, bool comConfirmacao) =>
        comConfirmacao ? publicacoes with { RegraDeHomologacao = HomologacaoDasInscricoesDeTeste.Regra() } : publicacoes;

    private static FaseCronograma FaseQueHomologa(
        PublicacoesDaFase publicacoes, IReadOnlyList<BancaRequerida> bancas, bool coletaInscricao = false, bool coletaSolicitacaoIsencao = false,
        Guid? tipoFaseOrigemId = null, bool semUnidadeResponsavel = false) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            tipoFaseOrigemId ?? Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao, coletaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: semUnidadeResponsavel ? null : UnidadesDeTeste.Ceps),
        publicacoes,
        bancas).Value!;

    /// <summary>
    /// Processo estruturalmente conforme às QUATRO conferências estruturais: sem etapa (ImportacaoExterna +
    /// ClassificacaoImportada dispensam prova), atendimento, distribuição, classificação e
    /// cronograma coerente com uma única fase que produz resultado. Sem cascata (nenhuma
    /// modalidade SegueCascata) e sem exigências/regras de derivação/dados coletados — as quatro
    /// conferências ficam vazias/Ok até que o teste acrescente a única razão que quer isolar. A taxa vem declarada, porque publicar sem
    /// declará-la é recusado, e a convenção de contagem também, porque a janela de recurso da importação a exige.
    /// </summary>
    /// <summary>
    /// Define os itens num formulário obrigatório da fase da importação, a única fase do processo conforme: o processo de
    /// resultado importado não tem formulário na fase que coleta inscrição.
    /// </summary>
    internal static Result DefinirItensNaFaseDaImportacao(this ProcessoSeletivo processo, IReadOnlyList<DadoColetado> dados)
    {
        ArgumentNullException.ThrowIfNull(processo);

        GarantirFormularioNaFaseDaImportacao(processo);
        return processo.DefinirItens(dados, PapelDoFormularioDeTeste.Habilitacao);
    }

    /// <summary>Define os termos no formulário obrigatório da fase da importação.</summary>
    internal static Result DefinirTermosNaFaseDaImportacao(this ProcessoSeletivo processo, IReadOnlyList<TermoExigidoFormulario> termos)
    {
        ArgumentNullException.ThrowIfNull(processo);

        GarantirFormularioNaFaseDaImportacao(processo);
        return processo.DefinirTermos(termos, PapelDoFormularioDeTeste.Habilitacao);
    }

    private static void GarantirFormularioNaFaseDaImportacao(ProcessoSeletivo processo)
    {
        if (processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao) is not null)
        {
            return;
        }

        Result definido = processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, processo.CronogramaFases.Single().Id), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
    }

    internal static bool Painel(ConfiguracaoDeclarada configuracao, string codigo) =>
        Item(configuracao, CadastrosDeTeste.Para(ProcessoConformeFactory.Criar()), codigo).Ok;

    private static void DefinirPreenchimentoPadrao(ProcessoSeletivo processo, IReadOnlyList<ConfiguracaoDistribuicaoVagas>? distribuicao)
    {
        if (distribuicao is null)
        {
            ProcessoConformeFactory.DefinirPreenchimento(processo);
            return;
        }

        DefinirPreenchimentoPersonalizado(processo, distribuicao);
    }

    internal static void DefinirPreenchimentoPersonalizado(ProcessoSeletivo processo, IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicao)
    {
        string[] codigos = [.. distribuicao.SelectMany(static oferta => oferta.Modalidades)
            .Select(static modalidade => modalidade.Codigo).Distinct(StringComparer.Ordinal)];
        string[] federais = ["AC", "LI_EP", "LI_PCD", "LI_Q", "LI_PPI", "LB_EP", "LB_PCD", "LB_Q", "LB_PPI"];
        PreenchimentoDeclarado declarado = codigos.Length == federais.Length && codigos.ToHashSet(StringComparer.Ordinal).SetEquals(federais)
            ? PreenchimentoFederal() : PreenchimentoPersonalizado(codigos);
        Result resultado = processo.DefinirPreenchimentoDasVagas(declarado);
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static erro => erro.Error.Code)));
    }

    private static PreenchimentoDeclarado PreenchimentoFederal()
    {
        RegraCatalogo ocupacao = ApoioDoPreenchimentoDasVagas.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 0);
        RegraCatalogo quadro = ApoioDoPreenchimentoDasVagas.RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 0);
        string?[] ordem = [.. ocupacao.DeclaracaoDaRegra.GetProperty("ordem_de_ocupacao").EnumerateArray().Select(static item => item.GetString())];
        LinhaDeclarada[] linhas = [.. quadro.DeclaracaoDaRegra.GetProperty("quadro_de_remanejamento").EnumerateArray().Select(static item =>
            new LinhaDeclarada(item.GetProperty("modalidade").GetString(), item.TryGetProperty("destinos", out JsonElement destinos)
                ? [.. destinos.EnumerateArray().Select(static destino => destino.GetString())] : null))];
        return new(new(RegraDoCatalogoCitada.De(ocupacao)), new(RegraDoCatalogoCitada.De(quadro)), null, ordem, linhas);
    }

    private static PreenchimentoDeclarado PreenchimentoPersonalizado(string[] codigos)
    {
        LinhaDeclarada[] linhas = [.. codigos.Select(static codigo => new LinhaDeclarada(codigo, null))];
        RegraCatalogo ocupacao = RegrasDoPreenchimentoDeTeste.Gerar(TipoRegra.RegraOcupacaoVagas, JsonSerializer.Serialize(new { ordem_de_ocupacao = codigos }));
        RegraCatalogo quadro = RegrasDoPreenchimentoDeTeste.Gerar(TipoRegra.RegraQuadroRemanejamento,
            JsonSerializer.Serialize(new { quadro_de_remanejamento = codigos.Select(static codigo => new { modalidade = codigo }) }));
        return new(new(RegraDoCatalogoCitada.De(ocupacao)), new(RegraDoCatalogoCitada.De(quadro)), null, codigos, linhas);
    }

    internal static ProcessoSeletivo ProcessoConforme(
        IReadOnlyList<ConfiguracaoDistribuicaoVagas>? distribuicao = null,
        OrigemCandidatos origem = OrigemCandidatos.ImportacaoExterna)
    {
        ProcessoSeletivo processo = ProcessoVazioDaMatrizEstrutural(origem);

        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!)
            .IsSuccess.Should().BeTrue();
        processo.DefinirDistribuicaoVagas(distribuicao ?? [DistribuicaoAmpla(10)], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
        DefinirPreenchimentoPadrao(processo, distribuicao);
        processo.DefinirClassificacao(ClassificacaoImportada()).IsSuccess.Should().BeTrue();
        DeclararCronogramaDaImportacao(processo);
        DeclararTaxaSemCobranca(processo);
        ContagemDePrazosDeTeste.DeclararConvencao(processo);

        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        return processo;
    }

    private static void DeclararCronogramaDaImportacao(ProcessoSeletivo processo)
    {
        FaseCronograma fase = FaseBaseDaImportacao();
        ModalidadeDaConvocacaoCopiada[] modalidades = [.. processo.DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades)
            .DistinctBy(static modalidade => modalidade.Codigo)
            .Select(static modalidade => ModalidadeDaConvocacaoCopiada.Criar(modalidade.Codigo, modalidade.ModalidadeOrigemId))];
        ConferenciasDasBancasPorChave conferencias = new(fase.BancasRequeridas.Select(banca => new ConferenciaDaBancaDeclarada(
            banca.Chave, modalidades, [])));
        processo.DefinirCronogramaFases([fase], [], conferencias).IsSuccess.Should().BeTrue();
        DeclararFormularioDoRecurso(processo, fase);
    }

    internal static void RemoverFormularioDoRecurso(ProcessoSeletivo processo) =>
        processo.RemoverFormulario(CodigoDoFormulario.Criar(FormularioDoRecurso).Value!, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();

    internal static void TrocarCronogramaComFormularioDoRecurso(
        ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases, FaseCronograma faseDoRecurso)
    {
        RemoverFormularioDoRecurso(processo);
        FormularioDeTeste.TrocarCronograma(processo, fases).IsSuccess.Should().BeTrue();
        DeclararFormularioDoRecurso(processo, faseDoRecurso);
    }

    internal static void DeclararFormularioDoRecurso(ProcessoSeletivo processo, FaseCronograma fase)
    {
        processo.DefinirFormulario(new FormularioDeclarado(CodigoDoFormulario.Criar(FormularioDoRecurso).Value!, fase.Id, false), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
    }

    private static ProcessoSeletivo ProcessoVazioDaMatrizEstrutural(OrigemCandidatos origem) => ProcessoSeletivo.Criar(
        "PS Matriz Estrutural", TiposDeProcessoDeTeste.Sisu, origem, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

    internal static IReadOnlyList<ItemConformidade> Checklist(ProcessoSeletivo processo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo));

    /// <summary>Uma única pendência vermelha no checklist, a dada, e a publicação recusada com o código dado.</summary>
    internal static void AfirmarPendenciaUnicaERecusa(ProcessoSeletivo processo, string itemVermelho, string codigoDaRecusa)
    {
        Checklist(processo).Should().ContainSingle(i => !i.Ok).Which.Codigo.Should().Be(itemVermelho);
        ExigirPublicacaoRecusada(processo, codigoDaRecusa);
    }

    internal static void ExigirPublicacaoRecusada(ProcessoSeletivo processo, string codigoDaRecusa)
    {
        Result<VersaoConfiguracao> resultado = Publicar(processo);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(codigoDaRecusa);
    }

    internal static void DeclararTaxaSemCobranca(ProcessoSeletivo processo)
    {
        processo.DefinirTaxaInscricao(
            ConfiguracaoTaxaInscricao.Criar(cobra: false, valor: null, fundamentosCodigos: null).Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
    }
}
