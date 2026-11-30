namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.DadoCandidatoDeTeste;

/// <summary>
/// O ponto de resolução e o vínculo (binding) do dado: formato, prefixo coerente com a origem e a
/// referência da regra de derivação.
/// </summary>
public sealed class DadoCandidatoVinculoTests
{
    [Theory(DisplayName = "Dado do administrador não usa vínculo que exige código do sistema")]
    [InlineData(OrigemDado.Calculado, "ATRIBUTO_CANDIDATO:DADO")]
    [InlineData(OrigemDado.Calculado, "CLASSIFICACAO:DADO")]
    [InlineData(OrigemDado.Integracao, "INTEGRACAO:DADO")]
    public void Criar_DadoDoAdministradorComVinculoDeSistema_Recusa(OrigemDado origem, string binding) =>
        Criar(descritivo: Descritivo with { Codigo = "DADO" }, origem: origem, binding: binding)
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.VinculoExclusivoDeDadoDeSistema);

    [Theory(DisplayName = "Ponto de resolução ausente ou em branco é rejeitado")]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_PontoResolucaoAusente_Falha(string ponto)
    {
        Result<DadoCandidato> resultado = Criar(definicao: Definicao with { PontoResolucao = ponto });

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.PontoResolucaoObrigatorio);
    }

    [Fact(DisplayName = "Ponto de resolução fora do conjunto canônico de fases é rejeitado")]
    public void Criar_PontoResolucaoForaDoCanonico_Falha()
    {
        Result<DadoCandidato> resultado = Criar(definicao: Definicao with { PontoResolucao = "FASE_INEXISTENTE" });

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.PontoResolucaoInvalido);
    }

    // ─── Binding (ADR-0116) ─────────────────────────────────────────────────

    [Theory(DisplayName = "Binding ausente ou em branco é rejeitado")]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_BindingAusente_Falha(string binding)
    {
        Result<DadoCandidato> resultado = Criar(binding: binding);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.BindingObrigatorio);
    }

    [Theory(DisplayName = "Binding sem separador, ou com prefixo/referência vazios, é rejeitado como formato inválido")]
    [InlineData("CAMPO_FORMULARIO_COR_RACA")]
    [InlineData(":COR_RACA")]
    [InlineData("CAMPO_FORMULARIO:")]
    public void Criar_BindingFormatoInvalido_Falha(string binding)
    {
        Result<DadoCandidato> resultado = Criar(binding: binding);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.BindingFormatoInvalido);
    }

    [Theory(DisplayName = "Binding com prefixo incoerente com a origem é rejeitado")]
    [InlineData(OrigemDado.Declarado, "ATRIBUTO_CANDIDATO:COR_RACA")]
    [InlineData(OrigemDado.Declarado, "REGRA_DE_CALCULO:MODALIDADE")]
    [InlineData(OrigemDado.Calculado, "CAMPO_FORMULARIO:FAIXA_ETARIA")]
    [InlineData(OrigemDado.Integracao, "CAMPO_FORMULARIO:ANO_ENEM")]
    [InlineData(OrigemDado.Integracao, "REGRA_DE_CALCULO:ALGO")]
    public void Criar_BindingPrefixoIncoerenteComOrigem_Falha(OrigemDado origem, string binding)
    {
        Result<DadoCandidato> resultado = Criar(origem: origem, binding: binding);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.BindingPrefixoIncoerenteComOrigem);
        resultado.Errors.Single(e => e.Error.Code == DadoCandidatoErrorCodes.BindingPrefixoIncoerenteComOrigem).Field.Should().Be("binding");
    }

    [Fact(DisplayName = "A recusa de prefixo não repete o prefixo enviado")]
    public void Criar_BindingPrefixoIncoerente_NaoEcoa()
    {
        Result<DadoCandidato> resultado = Criar(origem: OrigemDado.Declarado, binding: "PREFIXO_TESTE:VALOR");

        FieldError erro = resultado.Errors.Single(e => e.Error.Code == DadoCandidatoErrorCodes.BindingPrefixoIncoerenteComOrigem);
        erro.Field.Should().Be("binding");
        erro.Error.Message.Should().NotContain("PREFIXO_TESTE").And.Contain("CAMPO_FORMULARIO");
    }

    [Fact(DisplayName = "REGRA_DE_CALCULO cuja referência não é o código do próprio dado é recusado")]
    public void Criar_BindingRegraDerivacaoReferenciaOutroDado_Falha()
    {
        Result<DadoCandidato> resultado = Criar(
            descritivo: Descritivo with { Codigo = "FAIXA_ETARIA" },
            origem: OrigemDado.Calculado,
            binding: "REGRA_DE_CALCULO:MODALIDADE");

        resultado.IsFailure.Should().BeTrue(
            "a regra de derivação referenciada é a do próprio dado — apontar para outro congelaria metadado de derivação alheio");
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.BindingReferenciaRegraIncoerente);
        resultado.Errors.Single(e => e.Error.Code == DadoCandidatoErrorCodes.BindingReferenciaRegraIncoerente).Field.Should().Be("binding");
        resultado.Error.Message.Should().NotContain("MODALIDADE").And.NotContain("FAIXA_ETARIA");
    }

    [Fact(DisplayName = "REGRA_DE_CALCULO cuja referência é o código do próprio dado é aceito")]
    public void Criar_BindingRegraDerivacaoReferenciaProprioDado_Aceita()
    {
        Result<DadoCandidato> resultado = Criar(
            descritivo: Descritivo with { Codigo = "MODALIDADE" },
            definicao: Definicao with { Dominio = TipoDoDado.Opcao, Cardinalidade = QuantidadeDeValores.VariosValores },
            origem: OrigemDado.Calculado,
            binding: "REGRA_DE_CALCULO:MODALIDADE");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "A mensagem de prefixo incoerente lista os dois prefixos aceitos quando a origem é derivada")]
    public void Criar_BindingPrefixoIncoerente_Derivado_MensagemListaOsDois()
    {
        Result<DadoCandidato> resultado = Criar(origem: OrigemDado.Calculado, binding: "CAMPO_FORMULARIO:X");

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Message.Should().Contain("ATRIBUTO_CANDIDATO")
            .And.Contain("REGRA_DE_CALCULO",
                "a origem derivada aceita dois prefixos — a mensagem precisa apontar ambos, não um só");
    }

    [Theory(DisplayName = "Binding com prefixo coerente com a origem é aceito")]
    [InlineData(OrigemDado.Declarado, "CAMPO_FORMULARIO:COR_RACA")]
    [InlineData(OrigemDado.Calculado, "ATRIBUTO_CANDIDATO:FAIXA_ETARIA")]
    // REGRA_DE_CALCULO referencia o próprio dado: a referência bate com o código DADO_QUALQUER.
    [InlineData(OrigemDado.Calculado, "REGRA_DE_CALCULO:DADO_QUALQUER")]
    [InlineData(OrigemDado.Integracao, "INTEGRACAO:ANO_ENEM")]
    public void Criar_BindingPrefixoCoerenteComOrigem_Aceita(OrigemDado origem, string binding)
    {
        // Atributo do candidato e integração só existem em dado de sistema.
        Result<DadoCandidato> resultado = Criar(
            descritivo: Descritivo with { Codigo = "DADO_QUALQUER" },
            definicao: Definicao with { Dominio = TipoDoDado.Numerico, FonteValores = null },
            origem: origem,
            binding: binding,
            sistema: true);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Binding.Should().Be(binding);
    }

    // ─── AdicionarValorDominio (ADR-0116) ───────────────────────────────────
}
