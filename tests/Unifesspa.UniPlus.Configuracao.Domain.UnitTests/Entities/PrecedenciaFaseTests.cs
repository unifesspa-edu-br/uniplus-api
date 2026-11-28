namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Duplicata e ciclo dependem do conjunto de arestas vivas no momento da
/// escrita — por isso são exercitadas contra listas de <see cref="PrecedenciaFase"/>
/// construídas via <see cref="Criar"/>, nunca por navegação/consulta do domínio
/// (ADR-0042). Self-loop não depende do grafo — só compara os dois códigos.
/// </summary>
public sealed class PrecedenciaFaseTests
{
    private static Result<PrecedenciaFase> Criar(
        string antecessora = "INSCRICAO",
        string sucessora = "HOMOLOGACAO_INSCRICOES",
        bool permiteSobreposicao = false,
        IReadOnlyList<PrecedenciaFase>? arestasVivas = null) =>
        PrecedenciaFase.Criar(antecessora, sucessora, permiteSobreposicao, arestasVivas ?? []);

    private static PrecedenciaFase Aresta(string antecessora, string sucessora) =>
        Criar(antecessora, sucessora).Value!;

    // ── Factory válida ─────────────────────────────────────────────────────────

    [Fact(DisplayName = "Aresta válida preenche os campos e fica ativa com Guid v7")]
    public void Criar_Valida_Aceita()
    {
        PrecedenciaFase aresta = Criar("INSCRICAO", "HOMOLOGACAO_INSCRICOES", permiteSobreposicao: true).Value!;

        aresta.Id.Should().NotBe(Guid.Empty);
        aresta.AntecessoraCodigo.Should().Be("INSCRICAO");
        aresta.SucessoraCodigo.Should().Be("HOMOLOGACAO_INSCRICOES");
        aresta.PermiteSobreposicao.Should().BeTrue();
        aresta.IsDeleted.Should().BeFalse();
    }

    // ── Formato e domínio canônico dos códigos ─────────────────────────────────

    [Theory(DisplayName = "Código de antecessora ausente ou fora do formato é rejeitado")]
    [InlineData("")]
    [InlineData("inscricao")]
    public void Criar_AntecessoraInvalida_Falha(string antecessora)
    {
        Result<PrecedenciaFase> r = Criar(antecessora: antecessora);

        r.IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "Código de antecessora fora do conjunto canônico é rejeitado")]
    public void Criar_AntecessoraForaDoCanonico_Falha()
    {
        Result<PrecedenciaFase> r = Criar(antecessora: "ENTREVISTA_FINAL");

        r.IsFailure.Should().BeTrue();
        r.Error!.Code.Should().Be(PrecedenciaFaseErrorCodes.AntecessoraForaDoConjuntoCanonico);
    }

    [Fact(DisplayName = "Código de sucessora fora do conjunto canônico é rejeitado")]
    public void Criar_SucessoraForaDoCanonico_Falha()
    {
        Result<PrecedenciaFase> r = Criar(sucessora: "ENTREVISTA_FINAL");

        r.IsFailure.Should().BeTrue();
        r.Error!.Code.Should().Be(PrecedenciaFaseErrorCodes.SucessoraForaDoConjuntoCanonico);
    }

    // A janela corre dentro das inscrições (UNI-REQ-0106), então a aresta que a
    // liga à coleta permite sobreposição. Referenciá-la nos dois sentidos é o que
    // prova que o código entrou também nas duas CHECKs de precedencias_entre_fases — sem
    // elas a fase existiria no cadastro e nenhuma aresta poderia apontar para ela.
    [Fact(DisplayName = "Solicitação de isenção é aceita como antecessora e como sucessora")]
    public void Criar_SolicitacaoIsencaoNosDoisSentidos_Aceita()
    {
        Result<PrecedenciaFase> comoSucessora = Criar(
            antecessora: "INSCRICAO",
            sucessora: FaseCanonicaCatalogo.CodigoSolicitacaoIsencao,
            permiteSobreposicao: true);

        Result<PrecedenciaFase> comoAntecessora = Criar(
            antecessora: FaseCanonicaCatalogo.CodigoSolicitacaoIsencao,
            sucessora: "HOMOLOGACAO_INSCRICOES");

        comoSucessora.IsSuccess.Should().BeTrue();
        comoSucessora.Value!.PermiteSobreposicao.Should().BeTrue();
        comoAntecessora.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Mensagem de código fora do conjunto canônico não ecoa o valor submetido")]
    public void Criar_ForaDoCanonico_NaoEcoaValorSubmetidoNaMensagem()
    {
        Result<PrecedenciaFase> r = Criar(antecessora: "ENTREVISTA_FINAL_MUITO_LONGA_PARA_TESTE");

        r.IsFailure.Should().BeTrue();
        r.Error!.Message.Should().NotContain("ENTREVISTA_FINAL_MUITO_LONGA_PARA_TESTE");
    }

    /// <summary>
    /// ADR-0125: os dois códigos são validados independentemente e acumulam, em
    /// vez de o primeiro em falha mascarar o segundo — paridade com o
    /// FluentValidation removido, que reportava cada campo em separado.
    /// </summary>
    [Fact(DisplayName = "Antecessora e sucessora ausentes ao mesmo tempo acumulam as duas violações rotuladas")]
    public void Criar_AmbosOsCodigosAusentes_AcumulaAsDuasViolacoesRotuladas()
    {
        Result<PrecedenciaFase> r = PrecedenciaFase.Criar(null, null, false, []);

        r.IsFailure.Should().BeTrue();
        r.Errors.Should().HaveCount(2);
        r.Errors[0].Field.Should().Be("antecessoraCodigo");
        r.Errors[0].Error.Code.Should().Be(PrecedenciaFaseErrorCodes.AntecessoraCodigoObrigatorio);
        r.Errors[1].Field.Should().Be("sucessoraCodigo");
        r.Errors[1].Error.Code.Should().Be(PrecedenciaFaseErrorCodes.SucessoraCodigoObrigatorio);
    }

    [Fact(DisplayName = "Criar sem a sobreposição recusa como obrigatório apontando o campo")]
    public void Criar_SemSobreposicao_RecusaComoObrigatorio()
    {
        Result<PrecedenciaFase> r = PrecedenciaFase.Criar("INSCRICAO", "HOMOLOGACAO_INSCRICOES", null, []);

        r.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("permiteSobreposicao", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Criar com a sobreposição falsa informada é aceito e grava o falso")]
    public void Criar_SobreposicaoFalsa_AceitaEGravaOFalso()
    {
        Result<PrecedenciaFase> r = PrecedenciaFase.Criar("INSCRICAO", "HOMOLOGACAO_INSCRICOES", false, []);

        r.IsSuccess.Should().BeTrue();
        r.Value!.PermiteSobreposicao.Should().BeFalse();
    }

    [Fact(DisplayName = "Antecessora, sucessora e sobreposição ausentes acumulam as três recusas, na ordem dos campos")]
    public void Criar_TudoAusente_AcumulaAsTresRecusasNaOrdem()
    {
        Result<PrecedenciaFase> r = PrecedenciaFase.Criar(null, null, null, []);

        r.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("antecessoraCodigo", PrecedenciaFaseErrorCodes.AntecessoraCodigoObrigatorio),
            ("sucessoraCodigo", PrecedenciaFaseErrorCodes.SucessoraCodigoObrigatorio),
            ("permiteSobreposicao", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Antecessora em formato inválido e sucessora fora do canônico acumulam as duas violações")]
    public void Criar_AntecessoraFormatoInvalidoESucessoraForaDoCanonico_AcumulaAsDuasViolacoes()
    {
        Result<PrecedenciaFase> r = Criar(antecessora: "inscricao", sucessora: "ENTREVISTA_FINAL");

        r.IsFailure.Should().BeTrue();
        r.Errors.Should().HaveCount(2);
        r.Errors[0].Error.Code.Should().Be(PrecedenciaFaseErrorCodes.AntecessoraCodigoFormatoInvalido);
        r.Errors[1].Error.Code.Should().Be(PrecedenciaFaseErrorCodes.SucessoraForaDoConjuntoCanonico);
    }

    [Fact(DisplayName = "Self-loop só é avaliado depois que os dois códigos passam na validação de formato")]
    public void Criar_AntecessoraInvalidaEIgualASucessora_ReportaFormatoNaoSelfLoop()
    {
        // "inscricao" (minúsculo) é formato inválido — se self-loop rodasse antes
        // da validação de formato, compararia strings desiguais ("inscricao" vs
        // "INSCRICAO" normalizado) e mascararia a causa raiz real.
        Result<PrecedenciaFase> r = Criar(antecessora: "inscricao", sucessora: "inscricao");

        r.IsFailure.Should().BeTrue();
        r.Errors.Should().OnlyContain(e => e.Error.Code == PrecedenciaFaseErrorCodes.AntecessoraCodigoFormatoInvalido
            || e.Error.Code == PrecedenciaFaseErrorCodes.SucessoraCodigoFormatoInvalido);
    }

    // ── Self-loop ──────────────────────────────────────────────────────────────

    [Fact(DisplayName = "Self-loop (antecessora igual à sucessora) é rejeitado")]
    public void Criar_SelfLoop_Falha()
    {
        Result<PrecedenciaFase> r = Criar(antecessora: "INSCRICAO", sucessora: "INSCRICAO");

        r.IsFailure.Should().BeTrue();
        r.Error!.Code.Should().Be(PrecedenciaFaseErrorCodes.SelfLoop);
    }

    // ── Aresta duplicada ───────────────────────────────────────────────────────

    [Fact(DisplayName = "Aresta duplicada (mesmo par já vivo) é rejeitada")]
    public void Criar_ArestaDuplicada_Falha()
    {
        PrecedenciaFase existente = Aresta("INSCRICAO", "HOMOLOGACAO_INSCRICOES");

        Result<PrecedenciaFase> r = Criar(
            "INSCRICAO", "HOMOLOGACAO_INSCRICOES", arestasVivas: [existente]);

        r.IsFailure.Should().BeTrue();
        r.Error!.Code.Should().Be(PrecedenciaFaseErrorCodes.ArestaDuplicada);
    }

    [Fact(DisplayName = "Mesma antecessora com sucessora diferente não é duplicata")]
    public void Criar_MesmaAntecessoraSucessoraDiferente_Aceita()
    {
        PrecedenciaFase existente = Aresta("INSCRICAO", "HOMOLOGACAO_INSCRICOES");

        Result<PrecedenciaFase> r = Criar(
            "INSCRICAO", "ENSALAMENTO", arestasVivas: [existente]);

        r.IsSuccess.Should().BeTrue();
    }

    // ── Ciclo ──────────────────────────────────────────────────────────────────

    [Fact(DisplayName = "Aresta que fecha ciclo direto (A→B, B→A) é rejeitada")]
    public void Criar_CicloDireto_Falha()
    {
        PrecedenciaFase existente = Aresta("INSCRICAO", "HOMOLOGACAO_INSCRICOES");

        Result<PrecedenciaFase> r = Criar(
            "HOMOLOGACAO_INSCRICOES", "INSCRICAO", arestasVivas: [existente]);

        r.IsFailure.Should().BeTrue();
        r.Error!.Code.Should().Be(PrecedenciaFaseErrorCodes.CicloDetectado);
    }

    [Fact(DisplayName = "Aresta que fecha ciclo transitivo (A→B→C, C→A) é rejeitada")]
    public void Criar_CicloTransitivo_Falha()
    {
        PrecedenciaFase ab = Aresta("INSCRICAO", "HOMOLOGACAO_INSCRICOES");
        PrecedenciaFase bc = Aresta("HOMOLOGACAO_INSCRICOES", "AVALIACAO");

        Result<PrecedenciaFase> r = Criar(
            "AVALIACAO", "INSCRICAO", arestasVivas: [ab, bc]);

        r.IsFailure.Should().BeTrue();
        r.Error!.Code.Should().Be(PrecedenciaFaseErrorCodes.CicloDetectado);
    }

    [Fact(DisplayName = "Aresta que não fecha ciclo (grafo acíclico) é aceita")]
    public void Criar_SemCiclo_Aceita()
    {
        PrecedenciaFase ab = Aresta("INSCRICAO", "HOMOLOGACAO_INSCRICOES");
        PrecedenciaFase bc = Aresta("HOMOLOGACAO_INSCRICOES", "AVALIACAO");

        Result<PrecedenciaFase> r = Criar(
            "INSCRICAO", "AVALIACAO", arestasVivas: [ab, bc]);

        r.IsSuccess.Should().BeTrue();
    }

    private static readonly (string Antecessora, string Sucessora)[] ArestasEstruturaisDoCiclo =
    [
        ("INSCRICAO", "HOMOLOGACAO_INSCRICOES"),
        ("RESULTADO_FINAL", "HABILITACAO"),
        ("HABILITACAO", "MATRICULA"),
        ("HETEROIDENTIFICACAO", "HOMOLOGACAO_RESULTADO_FINAL"),
    ];

    [Fact(DisplayName = "As quatro arestas de §3.3 formam um grafo acíclico entre si")]
    public void Criar_QuatroArestasEstruturais_FormamGrafoAciclico()
    {
        List<PrecedenciaFase> vivas = [];
        foreach ((string antecessora, string sucessora) in ArestasEstruturaisDoCiclo)
        {
            Result<PrecedenciaFase> r = PrecedenciaFase.Criar(antecessora, sucessora, false, vivas);
            r.IsSuccess.Should().BeTrue($"a aresta {antecessora}→{sucessora} não deveria fechar ciclo com as anteriores");
            vivas.Add(r.Value!);
        }

        vivas.Should().HaveCount(4);
    }

    // ── Atualização ────────────────────────────────────────────────────────────

    [Fact(DisplayName = "Atualizar troca PermiteSobreposicao mantendo o par imutável")]
    public void Atualizar_TrocaSobreposicao_MantemParImutavel()
    {
        PrecedenciaFase aresta = Aresta("INSCRICAO", "HOMOLOGACAO_INSCRICOES");
        Guid idOriginal = aresta.Id;

        Result resultado = aresta.Atualizar(true);

        resultado.IsSuccess.Should().BeTrue();
        aresta.PermiteSobreposicao.Should().BeTrue();
        aresta.AntecessoraCodigo.Should().Be("INSCRICAO");
        aresta.SucessoraCodigo.Should().Be("HOMOLOGACAO_INSCRICOES");
        aresta.Id.Should().Be(idOriginal);
    }

    [Fact(DisplayName = "Atualizar sem PermiteSobreposicao recusa como obrigatório e mantém o valor existente")]
    public void Atualizar_SemSobreposicao_RecusaComoObrigatorioENaoMuta()
    {
        PrecedenciaFase aresta = Criar(permiteSobreposicao: true).Value!;

        Result resultado = aresta.Atualizar(null);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("permiteSobreposicao");
        recusa.Error.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
        aresta.PermiteSobreposicao.Should().BeTrue();
    }

    [Fact(DisplayName = "Atualizar com PermiteSobreposicao falso é aceito: falso é resposta, ausente é que falta")]
    public void Atualizar_SobreposicaoFalsa_Aceita()
    {
        PrecedenciaFase aresta = Criar(permiteSobreposicao: true).Value!;

        Result resultado = aresta.Atualizar(false);

        resultado.IsSuccess.Should().BeTrue();
        aresta.PermiteSobreposicao.Should().BeFalse();
    }
}
