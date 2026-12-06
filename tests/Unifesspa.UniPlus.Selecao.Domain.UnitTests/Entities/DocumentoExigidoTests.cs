namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cobertura de <see cref="DocumentoExigido"/>: fábrica, guard de
/// coerência de aplicabilidade (CA-01) e <see cref="DocumentoExigido.DeterminaResultado"/>.
/// </summary>
public sealed class DocumentoExigidoTests
{
    private static Result<DocumentoExigido> Exigencia(
        Aplicabilidade? aplicabilidade = Aplicabilidade.Geral,
        bool obrigatorio = false,
        string? consequenciaDoDescumprimento = null,
        IReadOnlyList<CondicaoGatilho>? condicoes = null,
        IReadOnlyList<DocumentoExigidoBaseLegal>? basesLegais = null,
        int? tamanhoMaximoBytes = null) =>
        DocumentoExigido.Criar(ChaveLocal.Criar("exigencia_teste").Value, new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao),
            new AplicabilidadeDaExigencia(aplicabilidade, condicoes ?? []),
            new IndeferimentoDoDocumento(obrigatorio, consequenciaDoDescumprimento, basesLegais ?? []),
            new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, tamanhoMaximoBytes, null, null, null),
            null));

    private static CondicaoGatilho CondicaoQualquer() => CondicaoGatilho.Criar(
        0, "SEXO", Operador.Igual, JsonSerializer.SerializeToElement("MASCULINO")).Value!;

    [Theory]
    [InlineData("  ELIMINA_DO_PROCESSO  ")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Reidratar_IdentificadoresVaziosEConsequenciaOriginal_PreservaOsValores(string? consequencia)
    {
        Guid id = Guid.CreateVersion7();
        DocumentoExigido documento = DocumentoExigido.Reidratar(ChaveLocal.Criar("exigencia_teste").Value, id, new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(Guid.Empty, "LAUDO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(Guid.Empty, null, FormularioDeTeste.FormularioDaInscricao),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
            new IndeferimentoDoDocumento(false, consequencia, []),
            new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null, null),
            null));

        documento.Chave.Valor.Should().Be("exigencia_teste");
        documento.Id.Should().Be(id);
        documento.ExigidoNaFaseId.Should().Be(Guid.Empty);
        documento.TipoDocumentoOrigemId.Should().Be(Guid.Empty);
        documento.ConsequenciaDoDescumprimento.Should().BeNull();
    }
    [Fact(DisplayName = "CA-01: aplicabilidade ausente é recusada")]
    public void Criar_AplicabilidadeAusente_Recusa()
    {
        Result<DocumentoExigido> resultado = Exigencia(null);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.AplicabilidadeObrigatoria");
    }
    [Fact]
    public void Criar_AplicabilidadeNaoDeclarada_Recusa()
    {
        Result<DocumentoExigido> resultado = Exigencia(default(Aplicabilidade));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.AplicabilidadeObrigatoria");
    }
    [Fact(DisplayName = "GERAL/CONDICIONAL válidos são aceitos")]
    public void Criar_ValoresValidos_Aceita()
    {
        Exigencia(Aplicabilidade.Geral).Value!.Chave.Valor.Should().Be("exigencia_teste");
        Exigencia(Aplicabilidade.Condicional).IsSuccess.Should().BeTrue();
    }
    [Fact(DisplayName = "Consequência do descumprimento fora do vocabulário é recusada")]
    public void Criar_ConsequenciaInvalida_Recusa()
    {
        Result<DocumentoExigido> resultado = Exigencia(consequenciaDoDescumprimento: "REPROVA_TUDO");

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.ConsequenciaDoDescumprimentoInvalida");
    }
    [Fact(DisplayName = "ADR-0023: a mensagem de consequência inválida não ecoa o valor rejeitado")]
    public void Criar_ConsequenciaInvalida_MensagemNaoEcoaValorRejeitado()
    {
        Result<DocumentoExigido> resultado = Exigencia(consequenciaDoDescumprimento: "REPROVA_TUDO");

        resultado.Error!.Message.Should().Be("A consequência do descumprimento da exigência não é uma das consequências cadastradas.").And.NotContain("REPROVA_TUDO");
    }

    [Theory(DisplayName = "Consequências válidas são aceitas")]
    [InlineData("ELIMINA_DO_PROCESSO")]
    [InlineData("RETIRA_A_MODALIDADE")]
    [InlineData("RETIRA_O_ACRESCIMO")]
    public void Criar_ConsequenciaValida_Aceita(string consequencia) =>
        Exigencia(consequenciaDoDescumprimento: consequencia).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "CA-01: GERAL com condição viva é recusada")]
    public void GarantirCoerenciaAplicabilidade_GeralComCondicaoViva_Recusa()
    {
        DocumentoExigido exigencia = Exigencia(Aplicabilidade.Geral).Value!;

        DomainError? erro = exigencia.GarantirCoerenciaAplicabilidade(possuiCondicaoViva: true);

        erro.Should().NotBeNull();
        erro!.Code.Should().Be("DocumentoExigido.GeralComCondicao");
    }

    [Fact(DisplayName = "Criar recusa GERAL com condição real (e não parâmetro sintético)")]
    public void Criar_GeralComCondicaoReal_Recusa()
    {
        Result<DocumentoExigido> resultado = Exigencia(Aplicabilidade.Geral, condicoes: [CondicaoQualquer()]);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.GeralComCondicao");
    }

    [Fact(DisplayName = "Criar aceita CONDICIONAL com condição real e a anexa à coleção")]
    public void Criar_CondicionalComCondicaoReal_Aceita()
    {
        CondicaoGatilho condicao = CondicaoQualquer();
        DocumentoExigido exigencia = Exigencia(Aplicabilidade.Condicional, condicoes: [condicao]).Value!;

        exigencia.Condicoes.Should().ContainSingle(c => c.Id == condicao.Id);
        condicao.DocumentoExigidoId.Should().Be(exigencia.Id);
    }

    [Fact(DisplayName = "CA-01: GERAL sem condição viva é coerente (contraprova)")]
    public void GarantirCoerenciaAplicabilidade_GeralSemCondicaoViva_Aceita()
    {
        DocumentoExigido exigencia = Exigencia(Aplicabilidade.Geral).Value!;

        exigencia.GarantirCoerenciaAplicabilidade(possuiCondicaoViva: false).Should().BeNull();
    }

    [Fact(DisplayName = "CA-01: CONDICIONAL com condição viva é coerente (contraprova)")]
    public void GarantirCoerenciaAplicabilidade_CondicionalComCondicaoViva_Aceita()
    {
        DocumentoExigido exigencia = Exigencia(Aplicabilidade.Condicional).Value!;

        exigencia.GarantirCoerenciaAplicabilidade(possuiCondicaoViva: true).Should().BeNull();
    }

    [Theory]
    [InlineData(false, null, false)]
    [InlineData(true, null, true)]
    [InlineData(false, "ELIMINA_DO_PROCESSO", true)]
    [InlineData(true, "ELIMINA_DO_PROCESSO", true)]
    [InlineData(false, "RETIRA_A_MODALIDADE", true)]
    [InlineData(true, "RETIRA_A_MODALIDADE", true)]
    [InlineData(false, "RETIRA_O_ACRESCIMO", true)]
    [InlineData(true, "RETIRA_O_ACRESCIMO", true)]
    [InlineData(false, "SEM_EFEITO_NO_RESULTADO", false)]
    [InlineData(true, "SEM_EFEITO_NO_RESULTADO", false)]
    public void DeterminaResultado_Documento_ConsideraConsequencia(bool obrigatorio, string? consequencia, bool esperado) =>
        Exigencia(consequenciaDoDescumprimento: consequencia, obrigatorio: obrigatorio).Value!.DeterminaResultado().Should().Be(esperado);

    [Fact(DisplayName = "DeterminaResultado: obrigatória determina resultado")]
    public void DeterminaResultado_Obrigatoria_RetornaTrue() =>
        Exigencia(obrigatorio: true).Value!.DeterminaResultado().Should().BeTrue();

    [Fact(DisplayName = "DeterminaResultado: com consequência determina resultado")]
    public void DeterminaResultado_ComConsequencia_RetornaTrue() =>
        Exigencia(consequenciaDoDescumprimento: "ELIMINA_DO_PROCESSO").Value!.DeterminaResultado().Should().BeTrue();

    [Fact(DisplayName = "DeterminaResultado: facultativa e sem consequência não determina resultado (contraprova)")]
    public void DeterminaResultado_FacultativaSemConsequencia_RetornaFalse() =>
        Exigencia().Value!.DeterminaResultado().Should().BeFalse();

    [Fact(DisplayName = "Consequência composta só de espaços é normalizada para null (não determina resultado)")]
    public void Criar_ConsequenciaSoDeEspacos_NormalizaParaNull()
    {
        DocumentoExigido exigencia = Exigencia(consequenciaDoDescumprimento: "   ").Value!;

        exigencia.ConsequenciaDoDescumprimento.Should().BeNull();
        exigencia.DeterminaResultado().Should().BeFalse();
    }

    [Fact(DisplayName = "Tamanho máximo em bytes não positivo é recusado")]
    public void Criar_TamanhoMaximoBytesInvalido_Recusa()
    {
        Result<DocumentoExigido> resultado = Exigencia(tamanhoMaximoBytes: 0);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.TamanhoMaximoBytesInvalido");
    }

    [Fact(DisplayName = "ADR-0125: aplicabilidade ausente, consequência inválida e tamanho inválido acumulam no mesmo lote")]
    public void Criar_TresViolacoesIndependentes_AcumulaAsTresViolacoes()
    {
        Result<DocumentoExigido> resultado = Exigencia(
            null, consequenciaDoDescumprimento: "REPROVA_TUDO", tamanhoMaximoBytes: -1);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => e.Error.Code).Should().BeEquivalentTo(
        [
            "DocumentoExigido.AplicabilidadeObrigatoria",
            "DocumentoExigido.ConsequenciaDoDescumprimentoInvalida",
            "DocumentoExigido.TamanhoMaximoBytesInvalido",
        ]);
    }

    [Fact(DisplayName = "ValidarFormaBasica sem violação retorna lote vazio")]
    public void ValidarFormaBasica_SemViolacao_Vazio()
    {
        List<FieldError> erros = DocumentoExigido.ValidarFormaBasica(
            Aplicabilidade.Geral, consequenciaDoDescumprimento: null, quantidadeCondicoes: 0, dadosComprovados: null, obrigatorio: true);

        erros.Should().BeEmpty();
    }

    [Fact(DisplayName = "ValidarFormaBasica recusa a obrigatoriedade ausente no campo dela, com o código de campo obrigatório")]
    public void ValidarFormaBasica_ObrigatoriedadeAusente_RecusaNoCampo()
    {
        List<FieldError> erros = DocumentoExigido.ValidarFormaBasica(
            Aplicabilidade.Geral, consequenciaDoDescumprimento: null, quantidadeCondicoes: 0, dadosComprovados: null, obrigatorio: null);

        FieldError erro = erros.Should().ContainSingle().Subject;
        erro.Field.Should().Be("obrigatorio");
        erro.Error.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
    }

    [Theory(DisplayName = "A exigência cujo indeferimento declara só a obrigatoriedade é criada, seja ela verdadeira ou falsa")]
    [InlineData(true)]
    [InlineData(false)]
    public void Criar_IndeferimentoSoComObrigatoriedade_Aceita(bool obrigatorio)
    {
        Result<DocumentoExigido> criado = new Cenarios.DocumentoExigidoBuilder().ComIndeferimento(new IndeferimentoDoDocumento(obrigatorio, null, [])).Criar();

        criado.IsSuccess.Should().BeTrue();
        criado.Value!.Obrigatorio.Should().Be(obrigatorio);
    }

    [Fact(DisplayName = "ValidarFormaBasica com GERAL e quantidadeCondicoes > 0 reporta GeralComCondicao sem precisar de nenhuma condição resolvida")]
    public void ValidarFormaBasica_GeralComQuantidadeCondicoes_ReportaGeralComCondicao()
    {
        List<FieldError> erros = DocumentoExigido.ValidarFormaBasica(
            Aplicabilidade.Geral, consequenciaDoDescumprimento: null, quantidadeCondicoes: 1, dadosComprovados: null, obrigatorio: true);

        erros.Select(e => e.Error.Code).Should().BeEquivalentTo(["DocumentoExigido.GeralComCondicao"]);
    }

    // ── Base legal 1:N ──

    [Fact(DisplayName = "CA-06: BasesLegaisResolvidas exclui toda base PENDENTE")]
    public void BasesLegaisResolvidas_ExcluiPendente()
    {
        DocumentoExigidoBaseLegal pendente = DocumentoExigidoBaseLegal.Criar(
            "Referência pendente", TipoAbrangencia.Federal, StatusBaseLegal.Pendente, null).Value!;
        DocumentoExigidoBaseLegal resolvida = DocumentoExigidoBaseLegal.Criar(
            "Referência resolvida", TipoAbrangencia.Estadual, StatusBaseLegal.Resolvido, null).Value!;
        DocumentoExigido exigencia = Exigencia(basesLegais: [pendente, resolvida]).Value!;

        exigencia.BasesLegaisResolvidas().Should().ContainSingle().Which.Should().Be(resolvida);
    }

    [Fact(DisplayName = "BasesLegaisResolvidas retorna vazio quando só há PENDENTE (contraprova)")]
    public void BasesLegaisResolvidas_SoPendente_RetornaVazio()
    {
        DocumentoExigidoBaseLegal pendente = DocumentoExigidoBaseLegal.Criar(
            "Referência pendente", TipoAbrangencia.Federal, StatusBaseLegal.Pendente, null).Value!;
        DocumentoExigido exigencia = Exigencia(basesLegais: [pendente]).Value!;

        exigencia.BasesLegaisResolvidas().Should().BeEmpty();
    }

    // ── AplicavelPara ternário ──

    private static CondicaoGatilho CondicaoDe(string dado, Operador operador, string valorJson)
    {
        using JsonDocument documento = JsonDocument.Parse(valorJson);
        return CondicaoGatilho.Criar(0, dado, operador, documento.RootElement.Clone()).Value!;
    }

    [Fact(DisplayName = "AplicavelPara: GERAL é sempre Verdadeiro, gatilho nunca avaliado")]
    public void AplicavelPara_Geral_SempreVerdadeiro()
    {
        DocumentoExigido exigencia = Exigencia(Aplicabilidade.Geral).Value!;

        exigencia.AplicavelPara(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "AplicavelPara: CONDICIONAL sem condição viva (zero cláusulas) é Falso — estrutural, não ausência de dado")]
    public void AplicavelPara_CondicionalSemCondicoes_Falso()
    {
        DocumentoExigido exigencia = Exigencia(Aplicabilidade.Condicional).Value!;

        exigencia.AplicavelPara(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Falso);
    }

    [Fact(DisplayName = "AplicavelPara: CONDICIONAL cujo dado não está resolvido é Indeterminado, nunca Falso")]
    public void AplicavelPara_CondicionalComDadoAusente_Indeterminado()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional, condicoes: [CondicaoDe("SEXO", Operador.Igual, "\"MASCULINO\"")]).Value!;

        exigencia.AplicavelPara(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "AplicavelPara: CONDICIONAL com dado resolvido avalia normalmente (Verdadeiro/Falso)")]
    public void AplicavelPara_CondicionalComDadoResolvido_AvaliaNormalmente()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional, condicoes: [CondicaoDe("SEXO", Operador.Igual, "\"MASCULINO\"")]).Value!;

        Dictionary<string, DadoResolvido> dados = new() { ["SEXO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("MASCULINO")) };
        exigencia.AplicavelPara(dados).Should().Be(Ternario.Verdadeiro);

        Dictionary<string, DadoResolvido> dadosDivergentes = new() { ["SEXO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("FEMININO")) };
        exigencia.AplicavelPara(dadosDivergentes).Should().Be(Ternario.Falso);
    }

    // ── PodeAlcancarModalidade com DIFERENTE/NENHUM_DE ──

    [Fact(DisplayName = "PodeAlcancarModalidade: MODALIDADE DIFERENTE X alcança qualquer modalidade que não seja X")]
    public void PodeAlcancarModalidade_Diferente_AlcancaModalidadeDivergente()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional, condicoes: [CondicaoDe("MODALIDADE", Operador.Diferente, "\"LB_PPI\"")]).Value!;

        exigencia.PodeAlcancarModalidade("AC", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeTrue();
        exigencia.PodeAlcancarModalidade("LB_PPI", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeFalse();
    }

    [Fact(DisplayName = "PodeAlcancarModalidade: MODALIDADE NENHUM_DE [...] alcança qualquer modalidade fora da lista")]
    public void PodeAlcancarModalidade_NaoEm_AlcancaModalidadeForaDaLista()
    {
        DocumentoExigido exigencia = Exigencia(
            Aplicabilidade.Condicional,
            condicoes: [CondicaoDe("MODALIDADE", Operador.NenhumDe, "[\"LB_PPI\",\"LB_Q\"]")]).Value!;

        exigencia.PodeAlcancarModalidade("AC", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeTrue();
        exigencia.PodeAlcancarModalidade("LB_PPI", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeFalse();
        exigencia.PodeAlcancarModalidade("LB_Q", DadosDeModalidadeDeTeste.DoCatalogo).Should().BeFalse();
    }

    // ── Não-expiração do laudo de deficiência permanente sai de GATILHO,
    // sem campo especial: TIPO_DEFICIENCIA ALGUM_DE/NENHUM_DE {valores permanentes} já é inteiramente
    // coberto pelos operadores/avaliação ternária + o vocabulário de deficiência
    // — os 3 cenários abaixo usam SÓ esse código já existente,
    // provando que nenhuma produção nova é necessária para a exceção de idade.

    private static readonly string[] ValoresPermanentes = ["TEA", "AMPUTACAO"];

    private static DocumentoExigido ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador operador, string valorJson) =>
        Exigencia(Aplicabilidade.Condicional, condicoes: [CondicaoDe("TIPO_DEFICIENCIA", operador, valorJson)]).Value!;

    [Fact(DisplayName = "Laudo PERMANENTE — exigência SEM idade (ALGUM_DE permanentes) é Verdadeiro, exigência COM idade (NENHUM_DE permanentes) é Falso")]
    public void AplicavelPara_TipoDeficienciaPermanente_ExcecaoDeIdadeResolveCorretamente()
    {
        string listaPermanentes = JsonSerializer.Serialize(ValoresPermanentes);
        DocumentoExigido semIdadeExigidaEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.AlgumDe, listaPermanentes);
        DocumentoExigido comIdadeExigidaNaoEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.NenhumDe, listaPermanentes);

        Dictionary<string, DadoResolvido> dados = new() { ["TIPO_DEFICIENCIA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("TEA")) };

        semIdadeExigidaEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Verdadeiro,
            "TEA é permanente — a exigência SEM idade máxima (gatilhada por ALGUM_DE permanentes) se aplica");
        comIdadeExigidaNaoEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Falso,
            "TEA é permanente — a exigência COM idade máxima (gatilhada por NENHUM_DE permanentes) NÃO se aplica");
    }

    [Fact(DisplayName = "Laudo NÃO-PERMANENTE — o oposto: exigência SEM idade é Falso, exigência COM idade é Verdadeiro")]
    public void AplicavelPara_TipoDeficienciaNaoPermanente_ExcecaoDeIdadeResolveCorretamente()
    {
        string listaPermanentes = JsonSerializer.Serialize(ValoresPermanentes);
        DocumentoExigido semIdadeExigidaEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.AlgumDe, listaPermanentes);
        DocumentoExigido comIdadeExigidaNaoEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.NenhumDe, listaPermanentes);

        Dictionary<string, DadoResolvido> dados = new() { ["TIPO_DEFICIENCIA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("DEPRESSAO")) };

        semIdadeExigidaEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Falso,
            "DEPRESSAO não é permanente — a exigência SEM idade máxima (gatilhada por ALGUM_DE permanentes) NÃO se aplica");
        comIdadeExigidaNaoEmPermanentes.AplicavelPara(dados).Should().Be(Ternario.Verdadeiro,
            "DEPRESSAO não é permanente — a exigência COM idade máxima (gatilhada por NENHUM_DE permanentes) se aplica");
    }

    [Fact(DisplayName = "TIPO_DEFICIENCIA ausente — AMBAS as exigências ficam Indeterminado (fail-closed, nunca 'nenhuma se aplica')")]
    public void AplicavelPara_TipoDeficienciaAusente_AmbasIndeterminado()
    {
        string listaPermanentes = JsonSerializer.Serialize(ValoresPermanentes);
        DocumentoExigido semIdadeExigidaEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.AlgumDe, listaPermanentes);
        DocumentoExigido comIdadeExigidaNaoEmPermanentes =
            ExigenciaSemIdadeGatilhadaPorTipoDeficiencia(Operador.NenhumDe, listaPermanentes);

        Dictionary<string, DadoResolvido> semDados = [];

        semIdadeExigidaEmPermanentes.AplicavelPara(semDados).Should().Be(Ternario.Indeterminado);
        comIdadeExigidaNaoEmPermanentes.AplicavelPara(semDados).Should().Be(Ternario.Indeterminado);
    }
}
