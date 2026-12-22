namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ExemploDeProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ExemploDeProcessoSeletivoCronograma;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ExemploDeProcessoSeletivoDadosDoEdital;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ExemploDeProcessoSeletivoDocumentos;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ExemploDeProcessoSeletivoEntrada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ExemploDeProcessoSeletivoEtapas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ExemploDeProcessoSeletivoVagas;

internal static class ExemploDeProcessoSeletivoProcessoRico
{
    /// <summary>
    /// O agregado mais rico que o modelo permite: três etapas (uma de cada caráter),
    /// atendimento povoado, FADA com teto, <b>as quatro</b> variantes de desempate,
    /// classificação local com regras de eliminação de <b>todas</b> as variantes — duas delas do
    /// <b>mesmo</b> código — e duas ofertas de curso, uma sob a Lei 12.711 (com
    /// referência demográfica e as nove modalidades federais) e outra institucional, o cadastro de reserva das chamadas 1 (sem reserva) e 2, e a manifestação de interesse com confirmação a cada chamada.
    /// </summary>
    /// <remarks>
    /// A multiplicidade é deliberada: um decoder que indexasse as regras <b>por código</b>
    /// — em vez de acumulá-las numa lista — perderia a segunda <c>ELIMINACAO_NOTA_MINIMA_ETAPA</c>
    /// e o segundo <c>DESEMPATE_MAIOR_NOTA_ETAPA</c> em silêncio. Um exemplo com “uma de
    /// cada variante” não pegaria isso.
    /// </remarks>
    /// <param name="variante">Ver <see cref="EtapaId"/> — só distingue processos no mesmo Postgres entre testes de persistência.</param>
    /// <param name="permutar">Inverte a ordem de ENTRADA das coleções não ordenadas — nunca o conteúdo.</param>
    /// <param name="comRegrasDeComprovacao">
    /// Acrescenta as regras de comprovação dos documentos exigidos. É opcional porque os arquivos de
    /// referência do envelope rico (<c>envelope-rico.json</c>) e os testes de ida e volta esperam o
    /// exemplo sem ela: incluí-la sempre alteraria o envelope de todos os testes que usam <see cref="ProcessoRico"/>.
    /// </param>
    /// <param name="tiposDeDecisaoDaFaseFinal">Os tipos de decisão que a fase de resultado final declara; ausentes por padrão.</param>
    /// <param name="regraDeHomologacao">A regra de homologação das inscrições da fase de resultado preliminar; a do exemplo quando ausente.</param>
    /// <param name="comBancasExigidasNaPublicacao">
    /// Opt-in: acrescenta a banca de homologação das inscrições e a de 2ª instância e declara os recursos da fase e da etapa objetiva sem efeito suspensivo
    /// (a publicação recusa o processo sem as bancas e ainda não aceita o efeito). Fica fora por padrão porque a golden fixture
    /// (<c>envelope-rico.json</c>) congela as bancas e os efeitos de hoje do exemplo; só os testes que publicam o processo a pedem.
    /// </param>
    internal static ProcessoSeletivo ProcessoRico(
        int variante = 0, bool permutar = false, bool comRegrasDeComprovacao = false, IReadOnlyList<string?>? tiposDeDecisaoDaFaseFinal = null,
        int vagasOfertadasBaseDaLeiDeCotas = VagasOfertadasBaseDaLeiDeCotasDoExemplo, RegraDeHomologacaoDasInscricoes? regraDeHomologacao = null,
        bool comBancasExigidasNaPublicacao = false)
    {
        ProcessoSeletivo processo = NovoProcessoRico(variante);
        processo.DefinirReferenciaTemporalDados(
            ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 1, 31), null).Value!).IsSuccess.Should().BeTrue();
        DefinirCronogramaEEtapas(processo, variante, permutar, tiposDeDecisaoDaFaseFinal, regraDeHomologacao, comBancasExigidasNaPublicacao);
        DefinirOfertaEClassificacao(processo, variante, permutar, vagasOfertadasBaseDaLeiDeCotas);
        processo.DefinirPreenchimentoDasVagas(comBancasExigidasNaPublicacao
            ? PreenchimentoFederalDeTeste.Criar()
            : PreenchimentoFederalDeTeste.SemMomento(PreenchimentoFederalDeTeste.Criar())).IsSuccess.Should().BeTrue();
        DefinirFormularioDeInscricao(processo, permutar);
        FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases.Single(f => f.Codigo == "RESULTADO_PRELIMINAR").Id);
        DefinirCascataEDocumentos(processo, variante, permutar, comRegrasDeComprovacao);
        DefinirTaxaEOpcoesDeCurso(processo, permutar);
        DefinirCadastroDeReservaDoExemplo(processo, permutar);
        processo.DefinirManifestacaoDeInteresse("CONFIRMA_A_CADA_CHAMADA").IsSuccess.Should().BeTrue();
        if (comBancasExigidasNaPublicacao) DeclararPublicoEBancas(processo);
        return processo;
    }

    private static void DeclararPublicoEBancas(ProcessoSeletivo processo)
    {
        foreach (EtapaProcesso etapa in processo.Etapas)
            Cenarios.PublicoDasEtapasDeTeste.Declarar(processo, etapa);
        Cenarios.PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    // SiSU é baseado em ENEM — é o que admite ELIMINACAO-CORTE-REDACAO e ELIMINACAO_ZERO_EM_AREA.
    // O identificador é determinístico, como os ids das etapas: ele entra no envelope e a golden
    // congela os bytes. A variante o mantém único entre os testes que persistem o exemplo.
    internal static ProcessoSeletivo NovoProcessoRico(int variante)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS Rico 2026", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, UnidadeAdministradora,
            UnidadeAdministradoraDoExemplo(),
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!,
            identificadorLegivel: IdentificadorLegivel.Criar($"ps-rico-2026-v{variante}").Value);
        DefinirAlgoritmoDeContagem(processo);
        return processo;
    }

    internal static UnidadeAdministradoraSnapshot UnidadeAdministradoraDoExemplo() =>
        UnidadeAdministradoraSnapshot.Criar(
            "CEPS",
            "CEPS", "ceps", "Centro de Processos Seletivos", "PRO_REITORIA",
            new CidadeCopiadaDaUnidade("1504208", "Marabá", "PA")).Value!;

    // O exemplo tem fase com regra de recurso, e o prazo de interposição corre sobre dia
    // útil — logo a convenção de contagem é exigida para publicar.
    internal static void DefinirAlgoritmoDeContagem(ProcessoSeletivo processo) =>
        processo.DefinirAlgoritmoContagemPrazo(
            AlgoritmoDeContagemDoExemplo()).IsSuccess.Should().BeTrue();

    internal static void DefinirCronogramaEEtapas(
        ProcessoSeletivo processo, int variante, bool permutar, IReadOnlyList<string?>? tiposDeDecisaoDaFaseFinal,
        RegraDeHomologacaoDasInscricoes? regraDeHomologacao = null, bool comBancasExigidasNaPublicacao = false)
    {
        processo.DefinirCronogramaFases(
            Ordem([FaseInscricao(variante, comBancasExigidasNaPublicacao), FaseResultadoPreliminarComRecurso(variante, permutar, regraDeHomologacao, comBancasExigidasNaPublicacao), FaseResultadoFinal(variante, tiposDeDecisaoDaFaseFinal)], permutar), [], new([]))
            .IsSuccess.Should().BeTrue();
        processo.DefinirEtapas(Ordem([
            EtapaObjetiva(variante, permutar, semEfeitoSuspensivo: comBancasExigidasNaPublicacao),
            EtapaRedacao(variante),
            EtapaEntrevista(variante, permutar),
            EtapaDefesa(variante, permutar),
            .. EtapaDaNotaDoEnemSePublicavel(variante, comBancasExigidasNaPublicacao),
        ], permutar), new([])).IsSuccess.Should().BeTrue();
    }

    // A regra de homologação do exemplo confirma o retorno do INEP, que a publicação só aceita em processo com etapa de nota do ENEM;
    // o registro de referência não a tem, para os bytes congelados não mudarem.
    private static EtapaProcesso[] EtapaDaNotaDoEnemSePublicavel(int variante, bool comRequisitosDaPublicacao) =>
        comRequisitosDaPublicacao ? [Cenarios.EtapaDaNotaDoEnemDeTeste.Reidratar("etapa_nota_enem", EtapaId(5, variante), 5, "INSCRICAO")] : [];

    internal static void DefinirOfertaEClassificacao(ProcessoSeletivo processo, int variante, bool permutar, int vagasOfertadasBase)
    {
        DefinirAtendimentoEspecializadoDoExemplo(processo, permutar);
        processo.DefinirDistribuicaoVagas(
            Ordem([DistribuicaoLei12711(vagasOfertadasBase: vagasOfertadasBase), DistribuicaoLei12711(OfertaDireito, ("HUMANISTICA_I", "Humanística I"), vagasOfertadasBase)], permutar),
            DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        DefinirFada(processo);
        DefinirCriteriosDeDesempate(processo, variante, permutar);
        DefinirClassificacao(processo, variante, permutar);
        // Classificação baseada em ENEM exige ao menos uma edição admitida; a regra de homologação confirma as edições de 2024 a 2026.
        processo.DefinirOpcoesDoDado(
            "EDICOES_DO_ENEM", [.. new[] { "2024", "2025", "2026" }.Select(static (edicao, ordem) => new OpcaoNoDocumento(ordem, edicao, edicao))],
            null, 3, new(true, true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao)
            .IsSuccess.Should().BeTrue();
    }

    internal static void DefinirAtendimentoEspecializadoDoExemplo(ProcessoSeletivo processo, bool permutar) =>
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar(
            condicoes: Ordem<CondicaoOfertada>([
                CondicaoOfertada.Criar(new Guid("eeee0000-0000-4000-8000-000000000001"), AtendimentoEspecializado.CodigoCondicaoPcd, "Pessoa com deficiência"),
                CondicaoOfertada.Criar(new Guid("eeee0000-0000-4000-8000-000000000002"), "LACTANTE", "Lactante"),
            ], permutar),
            recursos: Ordem<RecursoOfertado>([
                RecursoOfertado.Criar(new Guid("ffff0000-0000-4000-8000-000000000001"), "LEDOR", "Ledor"),
                RecursoOfertado.Criar(new Guid("ffff0000-0000-4000-8000-000000000002"), "PROVA_AMPLIADA", "Prova ampliada"),
            ], permutar),
            tiposDeficiencia: Ordem<DeficienciaAtendida>([
                DeficienciaAtendida.Criar(new Guid("1111aaaa-0000-4000-8000-000000000001"), "DEFICIENCIA_VISUAL", "Deficiência visual"),
                DeficienciaAtendida.Criar(new Guid("1111aaaa-0000-4000-8000-000000000002"), "DEFICIENCIA_AUDITIVA", "Deficiência auditiva"),
            ], permutar)).Value!).IsSuccess.Should().BeTrue();

    internal static void DefinirFada(ProcessoSeletivo processo) =>
        processo.DefinirFada(aplica: true, configuracao: ConfiguracaoDoFada.Criar(
            Regra(RegraDoFada.Multiplicativo.Codigo(), 'b'),
            fator: 1.2000m,
            teto: 95.5000m,
            dadoElegibilidadeCodigo: FormularioDeTeste.DadoBooleanoDaInscricao,
            baseLegal: new BaseLegalCongelada(
                new Guid("baba0000-0000-4000-8000-000000000001"),
                "PORTARIA_UNIFESSPA_NO_2514_2023",
                "PORTARIA",
                "Portaria Unifesspa nº 2514/2023",
                "Institui inclusão regional para candidatos de municípios do interior",
                [
                    ("1504208", "Marabá", "PA"),
                    ("1501402", "Belém", "PA"),
                ])).Value!).IsSuccess.Should().BeTrue();

    // As CINCO variantes de parâmetros — e DUAS do mesmo código (MAIOR-NOTA-ETAPA em
    // ordens distintas), que um decoder indexado por código colapsaria em uma. A ordem
    // das áreas do desempate por área do ENEM não é a alfabética, para que uma
    // canonicalização que as reordenasse mudasse o envelope.
    internal static void DefinirCriteriosDeDesempate(ProcessoSeletivo processo, int variante, bool permutar) =>
        processo.DefinirCriteriosDesempate(Ordem([
            CriterioDesempate.Criar(1, Regra(RegraDeDesempate.Idoso.Codigo(), 'c'), new ParametrosDesempateIdoso(60)).Value!,
            CriterioDesempate.Criar(2, Regra(RegraDeDesempate.MaiorNotaNaEtapa.Codigo(), 'd'), new ParametrosDesempateMaiorNotaEtapa(EtapaId(1, variante))).Value!,
            CriterioDesempate.Criar(3, Regra(RegraDeDesempate.MaiorNotaNaEtapa.Codigo(), 'd'), new ParametrosDesempateMaiorNotaEtapa(EtapaId(2, variante))).Value!,
            CriterioDesempate.Criar(4, Regra(RegraDeDesempate.CondicaoSobreDado.Codigo(), 'e'), new ParametrosDesempatePredicadoDado(
                CondicaoDnf.Criar(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)).Value!,
            CriterioDesempate.Criar(5, Regra(RegraDeDesempate.MaiorIdade.Codigo(), 'f'), new ParametrosDesempateMaiorIdade()).Value!,
            CriterioDesempate.Criar(6, Regra(RegraDeDesempate.MaiorNotaPorAreaDoEnem.Codigo(), '8'), new ParametrosDesempateMaiorNotaAreaEnem(["REDACAO", "MATEMATICA", "LINGUAGENS"])).Value!,
        ], permutar)).IsSuccess.Should().BeTrue();

    internal static void DefinirClassificacao(ProcessoSeletivo processo, int variante, bool permutar) =>
        processo.DefinirClassificacao(ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo(), 'a'),
            RegraArredondamento = Regra(RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco.Codigo(), '2'),
            CasasArredondamento = 3,
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), '3'),
            RegrasEliminacao = RegrasDeEliminacao(variante),
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
            QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(inverterOrdem: permutar),
            EscalaNotaFinal = 100m,
        }).Value!).IsSuccess.Should().BeTrue();

    internal static List<RegraEliminacao> RegrasDeEliminacao(int variante) =>
    [
        // DUAS do mesmo código, parâmetros distintos — o PS Convênios exige exatamente isso.
        RegraEliminacao.Criar(Regra(RegraDeEliminacaoPorCalculo.NotaMinimaNaEtapa.Codigo(), '4'), new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaId(1, variante), 45.0000m)).Value!,
        RegraEliminacao.Criar(Regra(RegraDeEliminacaoPorCalculo.NotaMinimaNaEtapa.Codigo(), '4'), new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaId(2, variante), 30.5000m)).Value!,
        RegraEliminacao.Criar(Regra(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem.Codigo(), '5'), new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400.0000m)).Value!,
        RegraEliminacao.Criar(Regra(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem.Codigo(), '6'), new ParametrosEliminacaoPorZeroEmAreaDoEnem()).Value!,
        RegraEliminacao.Criar(Regra(RegraDeEliminacaoPorCalculo.FaltaEmDiaDeProvaDoEnem.Codigo(), '0'), new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem()).Value!,
        RegraEliminacao.Criar(Regra(RegraDeEliminacaoPorCalculo.AusenciaNaEtapa.Codigo(), '7'), new ParametrosEliminacaoPorAusenciaNaEtapa(EtapaId(3, variante))).Value!,
    ];

    internal static void DefinirFormularioDeInscricao(ProcessoSeletivo processo, bool permutar)
    {
        DefinirDadosColetados(processo, permutar);
        PredicadoDnf corPreta = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!)]).Value!;
        DefinirTituloETermos(processo, corPreta);
        DefinirPaginasDoFormulario(processo, corPreta);
        DefinirRegrasDeDerivacao(processo, permutar);
    }

    // Coleta de dados + derivação (§7.4): COR_RACA vem da seção do conjunto básico,
    // sem pré-condição; RENDA depende de COR_RACA (pré-condição); a modalidade do candidato é
    // derivada das regras das modalidades ofertadas, e a das cotas de renda cita COR_RACA e
    // RENDA. Exercita, no mesmo snapshot, as arestas de produção, pré-condição e derivação,
    // com predicado DNF de duas condições numa cláusula. A seção traz também a UF do Geo, seleção com as
    // UFs congeladas, e o município, sem lista, que cita a UF. A renda acima de dez salários
    // impede a inscrição de quem se declarou preto, com a mensagem ao candidato.
    internal static void DefinirDadosColetados(ProcessoSeletivo processo, bool permutar) =>
        processo.DefinirItens(Ordem([
            .. FormularioDeTeste.DadosBasicos(),
            DadoDeRenda(),
            DadoDeConclusaoDoEnsinoMedio(),
            // A classificação é baseada em ENEM: a inscrição pede a edição, entre as admitidas.
            FormularioDeTeste.CampoDaEdicaoDoEnem(3),
            DadoDeOpcaoPelaEscolaPublica(),
        ], permutar), grupos: [ComposicaoFamiliar(permutar)]).IsSuccess.Should().BeTrue();

    internal static DadoColetado DadoDeRenda() =>
        DadoColetadoDeTeste.Coletando("RENDA", 1)
            .ComRotulo("Faixa de renda familiar")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ExibidoQuando(ExibicaoDeTeste.Quando("COR_RACA", Operador.Igual, "PRETA"))
            .ComImpedimento(new Impedimento(
                PredicadoDnf.CriarDeCondicoesAgrupadas(
                [
                    (0, CondicaoDnf.Criar("RENDA", Operador.Igual, JsonSerializer.SerializeToElement("ACIMA_10_SM")).Value!),
                    (0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!),
                ]).Value!,
                "A renda declarada está acima do limite deste processo."))
            .Construir();

    // A faixa de data com os dois tipos de limite: uma data fixa e o dia do envio deslocado.
    internal static DadoColetado DadoDeConclusaoDoEnsinoMedio() =>
        DadoColetadoDeTeste.Coletando("CONCLUSAO_ENSINO_MEDIO", 4)
            .ComRotulo("Data de conclusão do ensino médio")
            .DoTipo(TipoDeCampo.Data)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComRestricoes(new FaixaDeData(LimiteDeData.Fixo(new DateOnly(1950, 1, 1)), LimiteDeData.NoEnvio(anos: 0, dias: -1)))
            .Construir();

    // A opção pelas vagas de escola pública, de que a opção pelas cotas da lei depende.
    internal static DadoColetado DadoDeOpcaoPelaEscolaPublica() =>
        DadoColetadoDeTeste.Coletando(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, 5)
            .ComRotulo("Deseja concorrer às vagas de escola pública?")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .Construir();

    // Formulário de inscrição (UNI-REQ-0086): título e um termo com exibição e
    // obrigatoriedade condicionais, e um segundo termo com a outra forma publicável de aceite — o
    internal static void DefinirTituloETermos(ProcessoSeletivo processo, PredicadoDnf corPreta)
    {
        processo.DefinirTitulo("Formulário de Inscrição — PS Rico 2026").IsSuccess.Should().BeTrue();
        processo.DefinirTermos(
            [
                Termo("DECLARACAO_PERTENCIMENTO", 0, exibicao: corPreta, obrigatoriedade: Obrigatoriedade.Quando(corPreta)),
                Termo("AUTORIZACAO_REGISTRO_DE_ACESSO", 1),
            ]).IsSuccess.Should().BeTrue();
    }

    // Seção com exibição condicional: aparece só para quem se declarou preto — o decoder remonta
    // a exibição da seção junto das demais páginas.
    internal static void DefinirPaginasDoFormulario(ProcessoSeletivo processo, PredicadoDnf corPreta)
    {
        FormularioProcesso inscricao = processo.FormularioDoCodigo(FormulariosDoProcessoDeTeste.Inscricao)!;
        processo.DefinirFormulario(inscricao.Declarado, inscricao.Titulo, [
                FormularioDeTeste.Paginas()[0],
                PaginaDoFormulario.Criar(new PaginaEstrutura(FormularioDeTeste.Secao, 1, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
                PaginaDoFormulario.Criar(new PaginaEstrutura("PERTENCIMENTO", 2, TipoPaginaFormulario.Secao, null), "Pertencimento", null, null, corPreta).Value!,
                PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 3, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
            ], itensDaCriacao: null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
    }

    // A lista EXTERNA de configurações de derivação é ordenada por codigoDado na projeção, e a
    // de regras, pela ordem; sem dois itens em cada uma, a permutação não seria exercitada.
    // Cita COR_RACA e RENDA (coletados), sem ciclo.
    internal static void DefinirRegrasDeDerivacao(ProcessoSeletivo processo, bool permutar) =>
        processo.DefinirRegrasDerivacao(Ordem([
            DerivacaoDoRegimeDeIngresso(permutar),
            DerivacaoDoEgressoDeEscolaPublica(),
            DerivacaoDoPretoDeclarado(),
        ], permutar)).IsSuccess.Should().BeTrue();

    internal static ConfiguracaoDerivacaoDado DerivacaoDoRegimeDeIngresso(bool permutar) =>
        ConfiguracaoDerivacaoDado.Criar("REGIME_INGRESSO", Ordem([
            RegraDerivacaoConfigurada.Criar(0, "AMPLA", null).Value!,
            RegraDerivacaoConfigurada.Criar(1, "COTISTA", Ordem([
                CondicaoRegraDerivacao.Criar(0, "COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!,
                CondicaoRegraDerivacao.Criar(0, "RENDA", Operador.Igual, JsonSerializer.SerializeToElement("ATE_1_SM")).Value!,
            ], permutar)).Value!,
        ], permutar)).Value!;

    // O egresso de escola pública, de que a opção pelas cotas da lei depende.
    internal static ConfiguracaoDerivacaoDado DerivacaoDoEgressoDeEscolaPublica() =>
        ConfiguracaoDerivacaoDado.Criar(OrigemEscolar.DadoEgresso, [
            RegraDerivacaoConfigurada.Criar(0, null, [
                CondicaoRegraDerivacao.Criar(0, OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!,
            ]).Value!,
        ]).Value!;

    // Derivado booleano: as regras não contribuem código, e o registro publicado grava contribui nulo.
    internal static ConfiguracaoDerivacaoDado DerivacaoDoPretoDeclarado() =>
        ConfiguracaoDerivacaoDado.Criar("PRETO_DECLARADO", [
            RegraDerivacaoConfigurada.Criar(0, null, [
                CondicaoRegraDerivacao.Criar(0, "COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!,
            ]).Value!,
        ]).Value!;

    // Cascata de remanejamento: as 8 modalidades federais de
    // DistribuicaoLei12711 já são SegueCascata.
    // A matriz legal completa (8×7, fallback AC) é o que mantém este exemplo PUBLICÁVEL.
    internal static void DefinirCascataEDocumentos(ProcessoSeletivo processo, int variante, bool permutar, bool comRegrasDeComprovacao)
    {
        processo.DefinirCascataRemanejamento(CascataLegalCompleta(permutar)).IsSuccess.Should().BeTrue();

        // As referências do envelope rico incluem as regras somente quando solicitadas.
        if (comRegrasDeComprovacao)
        {
            processo.DefinirDocumentosExigidos(RegrasDeComprovacaoRicas(variante, permutar))
                .IsSuccess.Should().BeTrue();
        }
    }

    // Taxa de inscrição e isenção: o exemplo RICO cobra taxa e referencia os
    // dois fundamentos — a combinação "cobra-com-fundamentos" do CA-08, que o exemplo BASE
    // (sem cobrança) não cobre.
    internal static void DefinirTaxaEOpcoesDeCurso(ProcessoSeletivo processo, bool permutar)
    {
        processo.DefinirTaxaInscricao(
            ConfiguracaoTaxaInscricao.Criar(
                cobra: true,
                valor: 150.00m,
                fundamentosCodigos: Ordem(["CADASTRO_UNICO", "DOACAO_MEDULA_OSSEA"], permutar)).Value!).IsSuccess.Should().BeTrue();
        // O exemplo rico oferta dois cursos e admite a segunda opção.
        processo.DefinirOpcoesDeCurso(new(2, false)).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
    }

    // A chamada 1 declara zero (sem reserva) e a 2 convoca duas pessoas da reserva por vaga e escolhe que a reserva só antecipa a habilitação; a ordem de entrada não muda o envelope.
    internal static void DefinirCadastroDeReservaDoExemplo(ProcessoSeletivo processo, bool permutar) =>
        processo.DefinirCadastroDeReserva(Ordem<CadastroDeReservaInformado?>([new(2, 2, "ANTECIPA_A_HABILITACAO"), new(1, 0, null)], permutar)).IsSuccess.Should().BeTrue();
}
