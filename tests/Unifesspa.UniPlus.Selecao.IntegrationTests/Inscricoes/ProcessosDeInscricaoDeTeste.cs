namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os processos de inscrição que os testes publicam: o conjunto básico, os campos próprios e a modalidade que deriva de resposta.</summary>
internal static class ProcessosDeInscricaoDeTeste
{
    private static FaseCronograma FaseDeResultadoFinal(int? edicaoDoEnem) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase_resultado_final").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: edicaoDoEnem is null, permitePedidoDeReenvio: false, coletaInscricao: edicaoDoEnem is null,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            Ordem: edicaoDoEnem is null ? 1 : 3, Inicio: new DateTimeOffset(edicaoDoEnem is null ? 2026 : 2101, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(edicaoDoEnem is null ? 2026 : 2101, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(edicaoDoExame: edicaoDoEnem ?? 2026, comConfirmacaoDoInep: edicaoDoEnem is not null),
        bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;

    internal static ProcessoSeletivo NovoProcessoDeInscricao(
        string nome,
        AtendimentoEspecializado? atendimento = null,
        IReadOnlyList<DadoColetado>? camposAdicionais = null,
        IReadOnlyList<ModalidadeSelecionada>? modalidades = null,
        string? dadoDoFator = null,
        bool comIsencao = false,
        ((string? Codigo, string? Rotulo) GrupoArea, int EdicaoDaHomologacao)? enem = null)
    {
        ProcessoSeletivo processo = ProcessoComAtendimento(nome, atendimento);
        DefinirOferta(processo, modalidades, enem?.GrupoArea);
        DefinirClassificacao(processo, enem is not null);
        DefinirCronogramaEEtapas(processo, comIsencao, enem?.EdicaoDaHomologacao);
        DefinirTaxaEFada(processo, comIsencao, dadoDoFator);
        DefinirCamposDaInscricao(processo, camposAdicionais, Obrigatoriedade.Sempre);
        DefinirFormularioDaIsencao(processo, comIsencao);
        processo.DefinirTitulo("Formulário de Inscrição").IsSuccess.Should().BeTrue();
        processo.DefinirTermos([ExemploDeProcessoSeletivoEntrada.Termo("DECLARACAO_VERACIDADE", 0)]).IsSuccess.Should().BeTrue();

        return processo;
    }

    /// <summary>
    /// Um processo publicado em que a modalidade deriva de uma resposta: a ampla concorrência só a quem
    /// declara a deficiência, para as três situações caberem numa oferta só.
    /// </summary>
    internal static ProcessoSeletivo ProcessoQueDerivaAModalidade(string nome)
    {
        DadoColetado concorrerPcd = DadoColetadoDeTeste.Coletando("CONCORRER_PCD", 1)
            .ComRotulo("Você quer concorrer às vagas para pessoa com deficiência?")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComClassificacao("SENSIVEL")
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();
        ModalidadeSelecionada ampla = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, RegraDeAplicabilidade = Clausulas([("CONCORRER_PCD", true)]), BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;
        return NovoProcessoDeInscricao(nome, camposAdicionais: [concorrerPcd], modalidades: [ampla]);
    }

    internal static ProcessoSeletivo ProcessoComFator(string nome, bool comIsencao = false)
    {
        DadoColetado pedeOFator = DadoColetadoDeTeste.Coletando("PEDE_O_FATOR", 1)
            .ComRotulo("Você solicita o Fator de Atenuação?")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();
        return NovoProcessoDeInscricao(nome, camposAdicionais: [pedeOFator], dadoDoFator: "PEDE_O_FATOR", comIsencao: comIsencao);
    }

    internal static PredicadoDnf Clausulas(params (string Dado, bool Valor)[][] clausulas) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. clausulas.SelectMany(static (atomos, indice) => atomos.Select(a =>
            (indice, CondicaoDnf.Criar(a.Dado, Operador.Igual, JsonSerializer.SerializeToElement(a.Valor)).Value!)))]).Value!;

    internal static ProcessoSeletivo ProcessoComUmCampo(string nome, string dado, Obrigatoriedade obrigatoriedade) =>
        NovoProcessoDeInscricao(nome, camposAdicionais:
        [
            DadoColetadoDeTeste.Coletando(dado, 1)
                .DeTexto("LIVRE")
                .ComObrigatoriedade(obrigatoriedade)
                .NaSecao(FormularioDeTeste.Secao)
                .Construir(),
        ]);

    /// <summary>O processo que deriva a modalidade da resposta a CONCORRER_PCD e ainda pede <paramref name="dado"/>, obrigatório.</summary>
    internal static ProcessoSeletivo ProcessoQueDerivaAModalidadeComUmCampo(string nome, string dado)
    {
        return NovoProcessoDeInscricao(
            nome, camposAdicionais: [PerguntaSobreConcorrerPcd(), CampoTextualObrigatorio(dado, 2)], modalidades: [AmplaAplicavelSoQuemConcorrePcd()]);
    }

    /// <summary>
    /// O processo cuja inscrição responde, além do formulário de inscrição, um formulário obrigatório na mesma fase
    /// para cada par de <paramref name="complementos"/>, cada um com o campo textual obrigatório dado.
    /// </summary>
    internal static ProcessoSeletivo ProcessoComFormulariosObrigatorios(string nome, params (string Formulario, string Dado)[] complementos)
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nome);
        Guid faseDaInscricao = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId!.Value;
        foreach ((string formulario, string dado) in complementos)
        {
            processo.DefinirFormularioSemConjuntoBasico(formulario, faseDaInscricao, obrigatorio: true);
            processo.DefinirDadosColetados(FormulariosDoProcessoDeTeste.Codigo(formulario), [CampoTextualObrigatorio(dado, 0)], FormularioDeTeste.CatalogoDeTeste)
                .IsSuccess.Should().BeTrue();
        }

        return processo;
    }

    private static DadoColetado PerguntaSobreConcorrerPcd() => DadoColetadoDeTeste.Coletando("CONCORRER_PCD", 1)
        .ComRotulo("Você quer concorrer às vagas para pessoa com deficiência?")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComClassificacao("SENSIVEL")
        .NaSecao(FormularioDeTeste.Secao)
        .Construir();

    private static DadoColetado CampoTextualObrigatorio(string dado, int ordem) => DadoColetadoDeTeste.Coletando(dado, ordem)
        .DeTexto("LIVRE")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .NaSecao(FormularioDeTeste.Secao)
        .Construir();

    private static ModalidadeSelecionada AmplaAplicavelSoQuemConcorrePcd() => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, RegraDeAplicabilidade = Clausulas([("CONCORRER_PCD", true)]), BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;

    private static void DefinirOferta(ProcessoSeletivo processo, IReadOnlyList<ModalidadeSelecionada>? modalidades, (string? Codigo, string? Rotulo)? grupoAreaEnem)
    {
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;
        processo.DefinirDistribuicaoVagas(
            [ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
                new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)), Modalidades = modalidades ?? [modalidade] },
                new DadosDaOfertaNoCadastro { GrupoAreaEnem = grupoAreaEnem, OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!],
            DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }


    // O processo que confirma o retorno do INEP tem etapa com a nota do ENEM, que só convive com a classificação pelos pesos por área do ENEM.
    private static void DefinirClassificacao(ProcessoSeletivo processo, bool comNotaDoEnem)
    {
        if (comNotaDoEnem)
        {
            processo.DefinirClassificacao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()).IsSuccess.Should().BeTrue();
            return;
        }

        processo.DefinirClassificacao(ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), "v1", new string('b', 64)),
            RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", new string('c', 64)),
        }).Value!).IsSuccess.Should().BeTrue();
    }


    private static void DefinirCronogramaEEtapas(ProcessoSeletivo processo, bool comIsencao, int? edicaoDoEnem)
    {
        processo.DefinirCronogramaFases(FasesDoCronograma(comIsencao, edicaoDoEnem), [], new([])).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = edicaoDoEnem is null ? EtapaDaProvaObjetiva() : EtapaDaNotaDoEnemDeTeste.Criar("etapa", 1, "IMPORTACAO_NOTAS_INEP");
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
    }

    private static List<FaseCronograma> FasesDoCronograma(bool comIsencao, int? edicaoDoEnem)
    {
        List<FaseCronograma> fases = [FaseDeResultadoFinal(edicaoDoEnem)];
        if (edicaoDoEnem is not null)
        {
            fases.Add(FaseDeInscricaoDoEnem());
            fases.Add(ProcessoSeletivoPublicavelSeeder.FaseDeImportacaoDoInep());
        }
        if (comIsencao)
        {
            // O período de isenção abre com a inscrição e fecha antes dela: é fase à parte.
            fases.Add(IsencaoDaTaxaDeTeste.FaseDeIsencaoDaTaxa(
                ordem: edicaoDoEnem is null ? 2 : 4, inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), fim: new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero)));
        }
        return fases;
    }

    private static FaseCronograma FaseDeInscricaoDoEnem() => FormularioDeTeste.FaseDeInscricao(1,
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), comPublicacao: false);

    private static EtapaProcesso EtapaDaProvaObjetiva() =>
        EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "RESULTADO_FINAL"),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;


    private static void DefinirTaxaEFada(ProcessoSeletivo processo, bool comIsencao, string? dadoDoFator)
    {
        processo.DefinirTaxaInscricao(
            (comIsencao
                ? ConfiguracaoTaxaInscricao.Criar(cobra: true, valor: 100m, fundamentosCodigos: ["CARENCIA_SOCIOECONOMICA"])
                : ConfiguracaoTaxaInscricao.Criar(cobra: false, valor: null, fundamentosCodigos: null)).Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
        if (dadoDoFator is not null)
        {
            ConfiguracaoDoFada fada = ConfiguracaoDoFada.Criar(ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('d', 64)), 1.20m, null, dadoDoFator, new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria de teste", "Inclusão regional", [("1504208", "Marabá", "PA")])).Value!;
            processo.DefinirFada(aplica: true, fada).IsSuccess.Should().BeTrue();
        }
    }


    internal static void DefinirComposicaoFamiliarOpcional(ProcessoSeletivo processo, IReadOnlyList<DadoColetado> camposAdicionais) =>
        DefinirCamposDaInscricao(processo, camposAdicionais, Obrigatoriedade.Nunca);

    private static GrupoColetado ComposicaoFamiliar(Obrigatoriedade obrigatoriedade)
    {
        GrupoColetado composicaoFamiliar = GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 0)
            .ComOcorrencias(0, null)
            .ComObrigatoriedade(obrigatoriedade)
            .ComCampos(
                CampoTextual("RG_NUMERO_MEMBRO", 0, "RG do membro", "IDENTIFICADOR"),
                CampoTextual("PARENTESCO_MEMBRO_FAMILIA", 1, "Parentesco", "PESSOAL"))
            .Construir();
        return composicaoFamiliar;
    }


    /// <summary>A inscrição deixa de perguntar a composição familiar, para o processo que a pergunta em outra fase.</summary>
    internal static void RetirarComposicaoFamiliar(ProcessoSeletivo processo) => DefinirCamposDaInscricao(processo, null, null);

    // Sem obrigatoriedade informada, a inscrição não pergunta a composição familiar.
    private static void DefinirCamposDaInscricao(ProcessoSeletivo processo, IReadOnlyList<DadoColetado>? camposAdicionais, Obrigatoriedade? obrigatoriedadeDaComposicaoFamiliar)
    {
        IReadOnlyList<GrupoColetado> grupos = obrigatoriedadeDaComposicaoFamiliar is { } obrigatoriedade ? [ComposicaoFamiliar(obrigatoriedade)] : [];

        DadoColetado rg = DadoColetadoDeTeste.Coletando("RG_NUMERO", 0)
            .ComRotulo("RG")
            .DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComClassificacao("IDENTIFICADOR")
            .Construir();
        processo.DefinirItens(
            [rg, .. camposAdicionais ?? []],
            grupos: grupos).IsSuccess.Should().BeTrue();
    }


    private static void DefinirFormularioDaIsencao(ProcessoSeletivo processo, bool comIsencao)
    {
        if (comIsencao)
        {
            IsencaoDaTaxaDeTeste.DefinirFormularioEDadosDaIsencao(processo, processo.CronogramaFases.Single(static f => f.ColetaSolicitacaoIsencao).Id);
        }
    }


    private static DadoColetado CampoTextual(string codigo, int ordem, string nome, string protecao) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ComRotulo(nome)
        .DeTexto("LIVRE")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComClassificacao(protecao)
        .Construir();


    private static ProcessoSeletivo ProcessoComAtendimento(string nome, AtendimentoEspecializado? atendimento)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            nome, TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

        processo.DefinirAtendimentoEspecializado(atendimento ?? AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.NewGuid(), "LEDOR", "Ledor")], []).Value!)
            .IsSuccess.Should().BeTrue();
        return processo;
    }

}
