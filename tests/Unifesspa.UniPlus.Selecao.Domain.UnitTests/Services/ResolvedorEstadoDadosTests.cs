namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O grafo de pré-condições resolvendo o estado de cada dado a partir das respostas
/// do candidato. A tabela de coleta usada aqui é a normativa da change (dez dados, com o gate de
/// escola pública em todos os opt-ins de subcota exceto a dimensão PcD).
/// </summary>
public sealed class ResolvedorEstadoDadosTests
{
    private static JsonElement Sim => JsonSerializer.SerializeToElement(true);

    private static JsonElement Nao => JsonSerializer.SerializeToElement(false);

    private static JsonElement Cor(string valor) => JsonSerializer.SerializeToElement(valor);

    private static (string Dado, Operador Operador, object Valor) Cond(string dado, Operador operador, JsonElement valor) => (dado, operador, valor);

    private static DadoColetado Dado(string codigo, int ordem, params (string Dado, Operador Operador, object Valor)[] condicoes) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ExibidoQuando(condicoes.Length == 0 ? null : ExibicaoDeTeste.QuandoTodas(condicoes))
            .Construir();

    /// <summary>
    /// A tabela normativa de coleta. O gate de escola pública abre as subcotas; a dimensão PcD é a
    /// exceção — é coletada antes e não depende dele, porque a modalidade de pessoa com
    /// deficiência fora da reserva federal independe de o candidato ser egresso de escola pública.
    /// </summary>
    private static IReadOnlyList<DadoColetado> TabelaNormativa() =>
    [
        Dado("PCD", 0),
        Dado("EGRESSO_ESCOLA_PUBLICA", 1),
        Dado("CONCORRER_PCD", 2, Cond("PCD", Operador.Igual, Sim)),
        .. SubcotasDoGateDeEscolaPublica(),
    ];

    private static (string Dado, Operador Operador, object Valor) EgressoDeEscolaPublica() => Cond("EGRESSO_ESCOLA_PUBLICA", Operador.Igual, Sim);

    private static DadoColetado[] SubcotasDoGateDeEscolaPublica() =>
    [
        Dado("CONCORRER_EP", 3, EgressoDeEscolaPublica()),
        Dado("COR_RACA", 4, EgressoDeEscolaPublica()),
        Dado("CONCORRER_PPI", 5, EgressoDeEscolaPublica(), Cond("COR_RACA", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "INDIGENA", "PRETA", "PARDA" }))),
        Dado("QUILOMBOLA", 6, EgressoDeEscolaPublica(), Cond("COR_RACA", Operador.Diferente, Cor("INDIGENA"))),
        Dado("CONCORRER_Q", 7, EgressoDeEscolaPublica(), Cond("QUILOMBOLA", Operador.Igual, Sim)),
        Dado("BAIXA_RENDA", 8, EgressoDeEscolaPublica()),
        Dado("CONCORRER_RENDA", 9, EgressoDeEscolaPublica(), Cond("BAIXA_RENDA", Operador.Igual, Sim)),
    ];

    /// <summary>As cores ofertadas ao candidato: o vocabulário normativo inteiro.</summary>
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> CoresOfertadas =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["COR_RACA"] = new HashSet<string>(["AMARELA", "BRANCA", "INDIGENA", "NAO_INFORMADO", "PARDA", "PRETA"], StringComparer.Ordinal),
        };

    private static IReadOnlyDictionary<string, DadoResolvido> Resolver(params (string Dado, JsonElement Valor)[] respostas) =>
        ResolverComOferta(CoresOfertadas, respostas);

    private static IReadOnlyDictionary<string, DadoResolvido> ResolverComOferta(
        IReadOnlyDictionary<string, IReadOnlySet<string>> oferta, params (string Dado, JsonElement Valor)[] respostas) =>
        ResolverDados(TabelaNormativa(), respostas, oferta: oferta);

    /// <summary>Sem formulários dados, os itens são todos de um formulário só, que não tem seção para eles.</summary>
    private static IReadOnlyDictionary<string, DadoResolvido> ResolverDados(
        IReadOnlyList<DadoColetado> dados,
        (string Dado, JsonElement Valor)[] respostas,
        IReadOnlyList<FormularioProcesso>? formularios = null,
        IReadOnlyList<DerivacaoDoDado>? derivacoes = null,
        IReadOnlyDictionary<string, IReadOnlySet<string>>? oferta = null)
    {
        FormularioProcesso unico = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        return ResolvedorEstadoDados.Resolver(
            formularios ?? [unico],
            formularios is null ? dados.Em(unico) : dados,
            derivacoes ?? [],
            respostas.ToDictionary(static r => r.Dado, static r => r.Valor, StringComparer.Ordinal),
            oferta ?? new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal));
    }

    [Fact(DisplayName = "Valor fora da oferta do processo não vale e nunca satisfaz condição")]
    public void RespostaForaDaOferta_NaoSatisfazCondicao()
    {
        Dictionary<string, IReadOnlySet<string>> semIndigena = new(StringComparer.Ordinal)
        {
            ["COR_RACA"] = new HashSet<string>(["PARDA", "PRETA"], StringComparer.Ordinal),
        };

        IReadOnlyDictionary<string, DadoResolvido> estados = ResolverComOferta(
            semIndigena,
            ("EGRESSO_ESCOLA_PUBLICA", Sim), ("COR_RACA", Cor("INDIGENA")), ("CONCORRER_PPI", Sim));

        estados["COR_RACA"].Estado.Should().Be(EstadoDado.Indeterminado, "a resposta fora da oferta não vale");
        estados["CONCORRER_PPI"].Estado.Should().NotBe(
            EstadoDado.Resolvido, "a condição cita INDIGENA, mas o valor não é ofertado e por isso não a satisfaz");
    }

    private static DadoColetado CorRacaComOpcoesPorEgresso()
    {
        PredicadoDnf egresso = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("EGRESSO_ESCOLA_PUBLICA", Operador.Igual, Sim).Value!)]).Value!;

        return DadoColetadoDeTeste.Coletando("COR_RACA", 1)
            .ComRotulo("Cor ou raça")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComRestricoes(new OpcoesPermitidas([new OpcoesCondicionadas(egresso, ["PRETA"]), new OpcoesCondicionadas(null, ["BRANCA"])]))
            .Construir();
    }

    [Fact(DisplayName = "Resposta fora das opções vigentes, condicionadas à resposta anterior, não vale")]
    public void RespostaForaDasOpcoesVigentes_NaoVale()
    {
        DadoColetado[] dados = [Dado("EGRESSO_ESCOLA_PUBLICA", 0), CorRacaComOpcoesPorEgresso()];

        IReadOnlyDictionary<string, DadoResolvido> estados = ResolverDados(dados, [("EGRESSO_ESCOLA_PUBLICA", Nao), ("COR_RACA", Cor("PRETA"))]);

        estados["COR_RACA"].Estado.Should().Be(EstadoDado.Indeterminado, "PRETA só é opção para quem é egresso de escola pública");
    }

    [Fact(DisplayName = "Campo que cita derivado de campos anteriores é avaliado com a derivação entre os campos")]
    public void CampoQueCitaDerivado_AvaliaADerivacao()
    {
        DerivacaoDoDado modalidade = ConfiguracaoDerivacaoDado.Criar("MODALIDADE",
            [RegraDerivacaoConfigurada.Criar(0, "LB_EP", [CondicaoRegraDerivacao.Criar(0, "EGRESSO_ESCOLA_PUBLICA", Operador.Igual, Sim).Value!]).Value!])
            .Value!.ParaDerivacaoDoDado(["LB_EP"]).Value!;
        DadoColetado[] dados =
        [
            Dado("EGRESSO_ESCOLA_PUBLICA", 0),
            Dado("CONCORRER_EP", 1, Cond("MODALIDADE", Operador.Igual, Cor("LB_EP"))),
        ];

        IReadOnlyDictionary<string, DadoResolvido> estados = ResolverDados(dados, [("EGRESSO_ESCOLA_PUBLICA", Nao)], derivacoes: [modalidade]);

        estados["CONCORRER_EP"].Estado.Should().Be(EstadoDado.NaoAplicavel, "quem não é egresso de escola pública não deriva LB_EP");
        estados.Keys.Should().BeEquivalentTo(["EGRESSO_ESCOLA_PUBLICA", "CONCORRER_EP"], "o derivado é avaliado, mas não é dado coletado");
    }

    [Fact(DisplayName = "Seção oculta pela exibição leva os seus campos a não aplicável")]
    public void SecaoOculta_CamposNaoAplicaveis()
    {
        FormularioProcesso inscricao = FormularioComSecaoDeCotas();

        IReadOnlyDictionary<string, DadoResolvido> estados = ResolverDados(
            [CampoNaSecao("EGRESSO_ESCOLA_PUBLICA", 0, "Egresso", "DADOS").Em(inscricao), CampoNaSecao("CONCORRER_EP", 1, "Concorrer", "COTAS").Em(inscricao)],
            [("EGRESSO_ESCOLA_PUBLICA", Nao), ("CONCORRER_EP", Sim)],
            formularios: [inscricao]);

        estados["CONCORRER_EP"].Estado.Should().Be(EstadoDado.NaoAplicavel, "a seção de cotas só aparece para quem é egresso de escola pública");
    }

    private static DadoColetado CampoNaSecao(string codigo, int ordem, string rotulo, string secao) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .ComRotulo(rotulo)
            .NaSecao(secao)
            .Construir();

    private static FormularioProcesso FormularioComSecaoDeCotas()
    {
        PredicadoDnf egresso = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("EGRESSO_ESCOLA_PUBLICA", Operador.Igual, Sim).Value!)]).Value!;
        return FormularioProcesso.Criar(
            FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, null), new CronogramaDoProcesso([]), null,
            [
                PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
                PaginaDoFormulario.Criar(new PaginaEstrutura("COTAS", 1, TipoPaginaFormulario.Secao, null), "Cotas", null, null, egresso).Value!,
                PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
            ]).Value!;
    }

    private static DadoColetado DeclaracaoDePertencimentoDaHabilitacao() => DadoColetadoDeTeste.Coletando("DECLARACAO_PERTENCIMENTO", 0)
        .ComRotulo("Declaração")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ExibidoQuando(ExibicaoDeTeste.Quando("COR_RACA", Operador.Igual, Cor("PRETA")))
        .Construir();

    private static DadoColetado CorRacaDaInscricao() => DadoColetadoDeTeste.Coletando("COR_RACA", 0)
        .ComRotulo("Cor ou raça")
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .Construir();

    [Fact(DisplayName = "Itens de dois formulários, com a mesma ordem, resolvem juntos, e o de um cita o dado do outro")]
    public void DoisFormularios_ResolvemJuntos()
    {
        FormularioProcesso inscricao = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso habilitacao = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);

        IReadOnlyDictionary<string, DadoResolvido> estados = ResolverDados(
            [DeclaracaoDePertencimentoDaHabilitacao().Em(habilitacao), CorRacaDaInscricao().Em(inscricao)], [("COR_RACA", Cor("BRANCA"))],
            formularios: [inscricao, habilitacao], oferta: CoresOfertadas);

        estados["COR_RACA"].Estado.Should().Be(EstadoDado.Resolvido);
        estados["DECLARACAO_PERTENCIMENTO"].Estado.Should().Be(
            EstadoDado.NaoAplicavel, "o item da habilitação depende da resposta dada no formulário de inscrição");
    }

    [Fact(DisplayName = "Opt-in condicionado à elegibilidade não é coletado quando a autodeclaração é negativa")]
    public void OptIn_SemElegibilidade_NaoAplicavel()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(("PCD", Nao), ("EGRESSO_ESCOLA_PUBLICA", Nao));

        estados["CONCORRER_PCD"].Estado.Should().Be(
            EstadoDado.NaoAplicavel,
            "quem não se declara com deficiência não vê a pergunta sobre concorrer na cota PcD");
        estados["PCD"].Estado.Should().Be(EstadoDado.Resolvido);
    }

    [Fact(DisplayName = "Candidato não egresso de escola pública não vê nenhuma subcota, mas vê a dimensão PcD")]
    public void SemEscolaPublica_SubcotasNaoAplicaveis_MasPcdSegue()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(("PCD", Sim), ("EGRESSO_ESCOLA_PUBLICA", Nao));

        foreach (string subcota in new[] { "CONCORRER_EP", "COR_RACA", "CONCORRER_PPI", "QUILOMBOLA", "CONCORRER_Q", "BAIXA_RENDA", "CONCORRER_RENDA" })
        {
            estados[subcota].Estado.Should().Be(EstadoDado.NaoAplicavel, $"'{subcota}' está atrás do gate de escola pública");
        }

        estados["CONCORRER_PCD"].Estado.Should().Be(
            EstadoDado.Indeterminado,
            "a dimensão PcD é a exceção ao gate — é perguntada, e aqui ainda não foi respondida");
    }

    [Fact(DisplayName = "Candidato indígena não vê o bloco quilombola, e isso não bloqueia o caminho PPI")]
    public void Indigena_BlocoQuilombolaSuprimido_CaminhoPpiSegue()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(
            ("PCD", Nao), ("EGRESSO_ESCOLA_PUBLICA", Sim), ("COR_RACA", Cor("INDIGENA")));

        estados["QUILOMBOLA"].Estado.Should().Be(
            EstadoDado.NaoAplicavel,
            "a exclusão mútua entre indígena e quilombola é pré-condição do bloco, não código");
        estados["CONCORRER_Q"].Estado.Should().Be(
            EstadoDado.NaoAplicavel,
            "sem o bloco quilombola, o opt-in decorre não-aplicável — nunca fica pendente à espera de resposta");
        estados["CONCORRER_PPI"].Estado.Should().Be(
            EstadoDado.Indeterminado,
            "indígena está no domínio PPI: a pergunta é feita e segue aberta, sem ser bloqueada pela supressão do bloco quilombola");
    }

    [Fact(DisplayName = "Candidato com cor/raça não informada VÊ o bloco quilombola — não informar não é declarar-se indígena")]
    public void CorRacaNaoInformada_VeBlocoQuilombola()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(
            ("PCD", Nao), ("EGRESSO_ESCOLA_PUBLICA", Sim), ("COR_RACA", Cor("NAO_INFORMADO")));

        estados["QUILOMBOLA"].Estado.Should().Be(
            EstadoDado.Indeterminado,
            "NAO_INFORMADO é diferente de INDIGENA, então a pré-condição é verdadeira e o campo é apresentado");
        estados["CONCORRER_PPI"].Estado.Should().Be(
            EstadoDado.NaoAplicavel,
            "NAO_INFORMADO não pertence ao domínio PPI — aí sim o opt-in não se aplica");
    }

    [Fact(DisplayName = "Pré-condição satisfeita e campo não respondido fica pendente, nunca dispensado")]
    public void PrecondicaoSatisfeita_SemResposta_Indeterminado()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(("PCD", Sim), ("EGRESSO_ESCOLA_PUBLICA", Sim));

        estados["CONCORRER_PCD"].Estado.Should().Be(
            EstadoDado.Indeterminado,
            "o candidato é PcD e a pergunta lhe foi feita — enquanto não responder, a exigência que depende disso segue em aberto");
    }

    [Fact(DisplayName = "Pré-condição indeterminada propaga indeterminação, não inaplicabilidade")]
    public void PrecondicaoIndeterminada_Propaga()
    {
        // EGRESSO_ESCOLA_PUBLICA não respondido: tudo que está atrás do gate fica em suspenso.
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(("PCD", Sim));

        estados["COR_RACA"].Estado.Should().Be(
            EstadoDado.Indeterminado,
            "decidir por não-aplicável aqui dispensaria em definitivo um campo que ainda pode vir a ser exigido");
        estados["CONCORRER_Q"].Estado.Should().Be(
            EstadoDado.Indeterminado,
            "a indeterminação atravessa a cadeia inteira de dependências");
    }

    [Fact(DisplayName = "Resposta de campo que deixou de ser aplicável não é aproveitada")]
    public void RespostaObsoleta_NaoEhAproveitada()
    {
        // O candidato havia se declarado egresso e respondido o bloco quilombola; depois mudou a
        // autodeclaração de escola pública para negativa. A resposta antiga continua no insumo.
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(
            ("PCD", Nao),
            ("EGRESSO_ESCOLA_PUBLICA", Nao),
            ("QUILOMBOLA", Sim),
            ("CONCORRER_Q", Sim));

        estados["QUILOMBOLA"].Estado.Should().Be(
            EstadoDado.NaoAplicavel,
            "a pré-condição passou a ser falsa — a resposta anterior não sobrevive à mudança a montante");
        estados["QUILOMBOLA"].Valor.Should().BeNull("um dado não-aplicável nunca carrega valor");
        estados["CONCORRER_Q"].Estado.Should().Be(EstadoDado.NaoAplicavel);
    }

    [Fact(DisplayName = "Resposta de dado que o processo não coleta é ignorada — o grafo é a autoridade")]
    public void RespostaOrfa_Ignorada()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(
            ("PCD", Nao), ("EGRESSO_ESCOLA_PUBLICA", Nao), ("DADO_QUE_NAO_EXISTE", Sim));

        estados.Should().NotContainKey(
            "DADO_QUE_NAO_EXISTE",
            "uma resposta órfã não pode criar um dado que a configuração do processo não prevê");
        estados.Should().HaveCount(10, "o resultado tem exatamente os dados coletados pelo processo");
    }

    /// <summary>
    /// A coleção chega embaralhada: CONCORRER_PCD (ordem 2, depende de PCD) vem ANTES de PCD (ordem 0) na lista, e
    /// o candidato respondeu PCD = NÃO. Na ordem certa (por coleta), PCD resolve primeiro, a pré-condição
    /// PCD IGUAL SIM avalia falso e CONCORRER_PCD é NÃO_APLICÁVEL. Na ordem errada (por coleção), CONCORRER_PCD é
    /// avaliado com PCD ainda ausente e resolve INDETERMINADO. Os dois estados são distintos, e é isso que dá poder
    /// de detecção ao teste.
    /// </summary>
    [Fact(DisplayName = "O resolvedor avalia na ordem de coleta, não na ordem em que os dados chegam na coleção")]
    public void Resolver_RespeitaOrdemDeColeta_NaoOrdemDaColecao()
    {
        IReadOnlyList<DadoColetado> embaralhado =
        [
            Dado("CONCORRER_PCD", 2, Cond("PCD", Operador.Igual, Sim)),
            Dado("EGRESSO_ESCOLA_PUBLICA", 1),
            Dado("PCD", 0),
        ];

        IReadOnlyDictionary<string, DadoResolvido> estados = ResolverDados(embaralhado, [("PCD", Nao)], oferta: CoresOfertadas);

        estados["CONCORRER_PCD"].Estado.Should().Be(
            EstadoDado.NaoAplicavel,
            "PCD já está resolvido (=NÃO) quando o opt-in é avaliado; avaliar na ordem da coleção o deixaria indeterminado por dependência ainda não vista");
    }

    [Fact(DisplayName = "Dado sem pré-condição é sempre coletado")]
    public void SemPrecondicao_SempreColetado()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver();

        estados["PCD"].Estado.Should().Be(EstadoDado.Indeterminado, "é perguntado a todos — aqui apenas ainda não respondido");
        estados["EGRESSO_ESCOLA_PUBLICA"].Estado.Should().Be(EstadoDado.Indeterminado);
    }

    [Fact(DisplayName = "Perfil completo de cotista: todos os blocos abertos resolvem com valor")]
    public void PerfilCompleto_TudoResolvido()
    {
        IReadOnlyDictionary<string, DadoResolvido> estados = Resolver(
            ("PCD", Nao), ("EGRESSO_ESCOLA_PUBLICA", Sim), ("COR_RACA", Cor("PARDA")), ("CONCORRER_EP", Nao),
            ("CONCORRER_PPI", Sim), ("QUILOMBOLA", Nao), ("BAIXA_RENDA", Sim), ("CONCORRER_RENDA", Sim));

        estados["CONCORRER_PPI"].Estado.Should().Be(EstadoDado.Resolvido);
        estados["CONCORRER_RENDA"].Estado.Should().Be(EstadoDado.Resolvido);
        estados["CONCORRER_Q"].Estado.Should().Be(
            EstadoDado.NaoAplicavel,
            "não se declarou quilombola, então o opt-in correspondente não é apresentado");
        estados["CONCORRER_PCD"].Estado.Should().Be(EstadoDado.NaoAplicavel);
    }
}
