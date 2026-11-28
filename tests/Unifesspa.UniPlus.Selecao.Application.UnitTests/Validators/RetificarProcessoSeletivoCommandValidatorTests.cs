namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Validators;

using AwesomeAssertions;

using FluentValidation.Results;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Validators.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Cobertura do <see cref="RetificarProcessoSeletivoCommandValidator"/>
/// (Story #759 T5 #786) — motivo obrigatório (ADR-0101), período válido e
/// referências obrigatórias mapeadas a 422 no boundary, antes do handler.
/// </summary>
public sealed class RetificarProcessoSeletivoCommandValidatorTests
{
    private static readonly RetificarProcessoSeletivoCommandValidator Validator = new();

    private static RetificarProcessoSeletivoCommand ComandoValido() => new(
        ProcessoSeletivoId: Guid.CreateVersion7(),
        Precondicao: PrecondicaoIfMatch.Curinga,
        Configuracao: "{}",
        Motivo: "Correção do prazo de inscrição",
        Edital: new EditalDeclarado(
            "001/2026-R1",
            new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.FromHours(-3)),
            new DateTimeOffset(2026, 2, 1, 23, 59, 59, TimeSpan.FromHours(-3)),
            Guid.CreateVersion7(),
            null),
        Ato: new DadosDoAto("CEPS", "EDITAL", 2026, new DateOnly(2026, 1, 2), "Diretor do CEPS", "EDITAL_RETIFICACAO"));

    [Fact(DisplayName = "Comando válido passa na validação")]
    public void Valido_Passa()
    {
        ValidationResult resultado = Validator.Validate(ComandoValido());
        resultado.IsValid.Should().BeTrue();
    }

    [Fact(DisplayName = "Motivo vazio atravessa a validação de forma — quem recusa é o domínio")]
    public void MotivoVazio_AtravessaOValidator()
    {
        ValidationResult resultado = Validator.Validate(ComandoValido() with { Motivo = "" });

        resultado.Errors.Should().NotContain(
            e => e.PropertyName == nameof(RetificarProcessoSeletivoCommand.Motivo),
            "ProcessoSeletivo.MotivoRetificacaoObrigatorio é a causa nomeada, e recusar aqui a tornava inalcançável");
    }

    [Fact(DisplayName = "Motivo dentro do limite cru mas que estoura o limite após NFC é recusado")]
    public void MotivoQueExpandeComNfc_AcimaDoLimite_Recusado()
    {
        // U+0958 (DEVANAGARI QA) é composição-excluída: NFC o decompõe em dois code points
        // (U+0915 U+093C). 501 chars crus (≤ 1000) viram 1002 após NFC — o valor
        // efetivamente persistido estoura o limite.
        string motivoQueExpande = new('\u0958', 501);

        ValidationResult resultado = Validator.Validate(ComandoValido() with { Motivo = motivoQueExpande });

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(RetificarProcessoSeletivoCommand.Motivo));
    }

    [Fact(DisplayName = "Motivo entre 1001 e 2000 chars é recusado — o ato em Publicações corta em 1000, e publicar antes de descobrir isso deixaria a retificação sem ato")]
    public void MotivoAcimaDoLimiteDoAto_Recusado()
    {
        // A coluna de Seleção aceitaria 2000, mas o mesmo motivo viaja para o ato normativo
        // (ADR-0108), cujo limite é 1000. Aceitar aqui publicaria o Edital com 204 e mataria
        // o registro do ato na dead letter: retificação publicada, ato nenhum.
        ValidationResult resultado = Validator.Validate(ComandoValido() with { Motivo = new string('a', 1500) });

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(RetificarProcessoSeletivoCommand.Motivo));
    }

    [Fact(DisplayName = "Item nulo na lista de anexos é recusado antes do handler, em vez de responder 500")]
    public void AnexoNulo_Recusado()
    {
        ValidationResult resultado = Validator.Validate(ComandoValido() with { Edital = ComandoValido().Edital with { Anexos = [null!] } });

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Select(static e => e.PropertyName).Should().Equal("anexos[0]");
    }

    [Fact(DisplayName = "O bloco do ato e o documento do edital ausentes não são do validator: a conferência do ato os recusa com o código de campo obrigatório")]
    public void AtoEDocumentoAusentes_NaoSaoDoValidator() =>
        Validator.Validate(ComandoValido() with { Ato = null, Edital = ComandoValido().Edital with { DocumentoEditalId = null } }).IsValid.Should().BeTrue();

    [Fact(DisplayName = "O número acima do limite e o anexo nulo são apontados nos campos do pedido, numero e anexos[i]")]
    public void NumeroEAnexoNulo_ApontamOsCamposDoPedido()
    {
        RetificarProcessoSeletivoCommand comando = ComandoValido();
        comando = comando with { Edital = comando.Edital with { Numero = new string('9', 300), Anexos = [null!] } };

        ValidationResult resultado = Validator.Validate(comando);

        resultado.Errors.Select(static e => e.PropertyName).Should().Equal("numero", "anexos[0]");
    }
}
