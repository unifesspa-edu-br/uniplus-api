namespace Unifesspa.UniPlus.Publicacoes.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As conferências que dependem de um dado só deixam de rodar quando esse dado foi recusado: o código
/// alterado depende do código; a sobreposição, da vigência (início e fim).
/// </summary>
public sealed class TipoAtoPublicadoRecusasDependentesTests
{
    private static readonly DateOnly Inicio = new(2026, 1, 1);

    private static IReadOnlyList<FieldError> RecusasDe(TipoAtoPublicadoDeTeste declaracao) =>
        TipoAtoPublicado.ValidarDeclaracao(declaracao.Declaracao()).Errors;

    [Fact(DisplayName = "O código é aceito quando a declaração não recusou outro campo nem o dele")]
    public void CodigoAceito_SemRecusaDoCodigo_Verdadeiro()
    {
        IReadOnlyList<FieldError> recusas = RecusasDe(new TipoAtoPublicadoDeTeste { Nome = "" });

        recusas.Should().ContainSingle();
        TipoAtoPublicado.CodigoAceito(recusas).Should().BeTrue();
    }

    [Theory(DisplayName = "O código recusado, por formato ou por ausência, não é aceito")]
    [InlineData("edital abertura")]
    [InlineData(null)]
    public void CodigoAceito_ComRecusaDoCodigo_Falso(string? codigo)
    {
        IReadOnlyList<FieldError> recusas = RecusasDe(new TipoAtoPublicadoDeTeste { Codigo = codigo });

        TipoAtoPublicado.CodigoAceito(recusas).Should().BeFalse();
    }

    [Fact(DisplayName = "A vigência declarada é devolvida mesmo com recusa de outro campo")]
    public void JanelaAceita_ComRecusaDeOutroCampo_DevolveInicioEFim()
    {
        DateOnly fim = Inicio.AddYears(1);
        TipoAtoPublicadoDeTeste declaracao = new() { Nome = "", VigenciaFim = fim };

        (DateOnly Inicio, DateOnly? Fim)? janela = TipoAtoPublicado.JanelaAceita(declaracao.Declaracao(), RecusasDe(declaracao));

        janela.Should().Be((Inicio, (DateOnly?)fim));
    }

    [Fact(DisplayName = "A vigência sem fim é devolvida com o fim nulo")]
    public void JanelaAceita_VigenciaAberta_DevolveFimNulo()
    {
        TipoAtoPublicadoDeTeste declaracao = new();

        (DateOnly Inicio, DateOnly? Fim)? janela = TipoAtoPublicado.JanelaAceita(declaracao.Declaracao(), RecusasDe(declaracao));

        janela.Should().Be((Inicio, (DateOnly?)null));
    }

    [Fact(DisplayName = "A vigência com fim igual ao início, recusada, não é devolvida")]
    public void JanelaAceita_FimIgualAoInicio_Nada()
    {
        TipoAtoPublicadoDeTeste declaracao = new() { Nome = "", VigenciaFim = Inicio };
        IReadOnlyList<FieldError> recusas = RecusasDe(declaracao);

        ResumoDasRecusas.De(recusas).Should().Equal(
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio),
            ("vigenciaFim", TipoAtoPublicadoErrorCodes.VigenciaFimAnteriorAoInicio));
        TipoAtoPublicado.JanelaAceita(declaracao.Declaracao(), recusas).Should().BeNull();
    }

    [Fact(DisplayName = "O início da vigência ausente, recusado como obrigatório, não é devolvido")]
    public void JanelaAceita_InicioAusente_Nada()
    {
        TipoAtoPublicadoDeTeste declaracao = new() { VigenciaInicio = null };
        IReadOnlyList<FieldError> recusas = RecusasDe(declaracao);

        ResumoDasRecusas.De(recusas).Should().Equal(("vigenciaInicio", CodigosDeValidacao.Obrigatorio));
        TipoAtoPublicado.JanelaAceita(declaracao.Declaracao(), recusas).Should().BeNull();
    }

    [Fact(DisplayName = "A recusa de vigência sobreposta aponta o início da vigência")]
    public void RecusaDeVigenciaSobreposta_ApontaOInicioDaVigencia()
    {
        FieldError recusa = TipoAtoPublicado.RecusaDeVigenciaSobreposta();

        ResumoDasRecusas.De([recusa]).Should().Equal(("vigenciaInicio", TipoAtoPublicadoErrorCodes.VigenciaSobreposta));
    }

    [Fact(DisplayName = "O código igual ao gravado não gera recusa")]
    public void ConferirCodigoInalterado_CodigoIgual_SemRecusa()
    {
        TipoAtoPublicado tipo = new TipoAtoPublicadoDeTeste().Criar().Value!;

        tipo.ConferirCodigoInalterado("EDITAL_ABERTURA").Should().BeNull();
    }

    [Fact(DisplayName = "O código diferente do gravado gera a recusa do campo do código")]
    public void ConferirCodigoInalterado_CodigoDiferente_ApontaOCodigo()
    {
        TipoAtoPublicado tipo = new TipoAtoPublicadoDeTeste().Criar().Value!;

        FieldError? recusa = tipo.ConferirCodigoInalterado("EDITAL_RETIFICACAO");

        ResumoDasRecusas.De([recusa!]).Should().Equal(("codigo", TipoAtoPublicadoErrorCodes.CodigoImutavel));
    }

    [Fact(DisplayName = "Atualizar soma a recusa do código alterado à do nome, como o tratador")]
    public void Atualizar_NomeRecusadoECodigoAlterado_SomaAsDuasRecusas()
    {
        TipoAtoPublicado tipo = new TipoAtoPublicadoDeTeste().Criar().Value!;

        Result resultado = tipo.Atualizar(new TipoAtoPublicadoDeTeste { Nome = "", Codigo = "EDITAL_RETIFICACAO" }.Declaracao());

        ResumoDasRecusas.De(resultado.Errors).Should().Equal(
            ("nome", TipoAtoPublicadoErrorCodes.NomeObrigatorio), ("codigo", TipoAtoPublicadoErrorCodes.CodigoImutavel));
        resultado.Error!.Code.Should().Be(TipoAtoPublicadoErrorCodes.NomeObrigatorio);
    }

    [Fact(DisplayName = "Atualizar com o código recusado por formato não o confere com o gravado")]
    public void Atualizar_CodigoRecusadoPorFormato_NaoSomaOCodigoAlterado()
    {
        TipoAtoPublicado tipo = new TipoAtoPublicadoDeTeste().Criar().Value!;

        Result resultado = tipo.Atualizar(new TipoAtoPublicadoDeTeste { Codigo = "edital abertura" }.Declaracao());

        ResumoDasRecusas.De(resultado.Errors).Should().ContainSingle().Which.Campo.Should().Be("codigo");
        resultado.Error!.Code.Should().NotBe(TipoAtoPublicadoErrorCodes.CodigoImutavel);
    }
}
