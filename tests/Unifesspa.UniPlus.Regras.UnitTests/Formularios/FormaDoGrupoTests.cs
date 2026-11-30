namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>A forma do grupo repetível, a mesma no processo e no modelo (UNI-REQ-0146).</summary>
public sealed class FormaDoGrupoTests
{
    [Theory]
    [InlineData(0, 1, null)]
    [InlineData(0, null, null)]
    [InlineData(1, null, null)]
    [InlineData(-1, 3, GrupoFormularioErrorCodes.ContagemIncoerente)]
    [InlineData(0, 0, GrupoFormularioErrorCodes.ContagemIncoerente)]
    [InlineData(3, 2, GrupoFormularioErrorCodes.ContagemIncoerente)]
    public void Conferir_MinimoEMaximoOpcional_MinimoNaoNegativoEMaximoNaoAbaixoDele(int minimo, int? maximo, string? esperado)
    {
        List<FieldError> erros = Conferir(minimo: minimo, maximo: maximo);

        erros.Select(static e => e.Error.Code).Should().Equal(esperado is null ? [] : [esperado]);
        erros.Select(static e => e.Field).Should().AllBe(minimo < 0 ? "ocorrencias.minimo" : "ocorrencias.maximo", "a recusa aponta o campo que está fora");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(FormaDoGrupo.MaximoDeSubitens + 1)]
    public void Conferir_QuantidadeDeCampos_ForaDoLimite_Recusa(int quantidade)
    {
        List<FieldError> erros = Conferir(subitens: [.. Enumerable.Range(0, quantidade).Select(static i => ((string?)$"CAMPO_{i}", (string?)null, false))]);

        erros.Should().ContainSingle().Which.Error.Code.Should().Be(GrupoFormularioErrorCodes.SubitensForaDoLimite);
    }

    [Theory]
    [InlineData("PARENTESCO_MEMBRO_FAMILIA", false)]
    [InlineData("COMPOSICAO", false)]
    [InlineData("PARENTESCO_MEMBRO_FAMILIA", true)]
    public void Conferir_RegraDoGrupoQueCitaOProprioGrupo_RecusaNaRegraQueCita(string citado, bool naObrigatoriedade)
    {
        List<FieldError> erros = naObrigatoriedade
            ? Conferir(obrigatoriedade: Obrigatoriedade.Quando(Predicado(citado)))
            : Conferir(exibicao: Predicado(citado));

        FieldError erro = erros.Should().ContainSingle().Subject;
        erro.Error.Code.Should().Be(GrupoFormularioErrorCodes.RegraAutorreferente);
        erro.Field.Should().Be(naObrigatoriedade ? "regras.obrigatoriedade.predicado" : "regras.exibicao");
        erro.Error.Message.Should().NotContain(citado);
    }

    [Fact]
    public void Conferir_ViolacoesIndependentes_SaemJuntas()
    {
        List<FieldError> erros = FormaDoGrupo.Conferir(" ", -1, null, new OcorrenciasDoGrupo(2, 1, IncluiCandidato: false), [], new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre));

        erros.Select(static e => e.Error.Code).Should().BeEquivalentTo(
        [
            GrupoFormularioErrorCodes.CodigoInvalido,
            GrupoFormularioErrorCodes.OrdemInvalida,
            GrupoFormularioErrorCodes.RotuloInvalido,
            GrupoFormularioErrorCodes.ContagemIncoerente,
            GrupoFormularioErrorCodes.SubitensForaDoLimite,
        ]);
    }

    [Fact]
    public void ConferirOGrupoSemOsCampos_CodigoOrdemEOcorrenciasInvalidos_DevolveAsTresRecusasEmOrdemESemRecusaDeCampo()
    {
        List<FieldError> erros = FormaDoGrupo.ConferirOGrupoSemOsCampos(
            "codigo-fora-do-formato", -1, "Composição familiar", new OcorrenciasDoGrupo(3, 2, IncluiCandidato: false));

        erros.Select(static e => e.Error.Code).Should().Equal(
            GrupoFormularioErrorCodes.CodigoInvalido,
            GrupoFormularioErrorCodes.OrdemInvalida,
            GrupoFormularioErrorCodes.ContagemIncoerente);
    }

    [Fact]
    public void ConferirOGrupoSemOsCampos_RotuloEmBranco_RecusaORotulo()
    {
        List<FieldError> erros = FormaDoGrupo.ConferirOGrupoSemOsCampos("COMPOSICAO", 1, " ", new OcorrenciasDoGrupo(0, 5, IncluiCandidato: false));

        erros.Should().ContainSingle().Which.Error.Code.Should().Be(GrupoFormularioErrorCodes.RotuloInvalido);
    }

    [Fact]
    public void Conferir_TudoInvalido_SegueAOrdemDoGrupoEDepoisDosCampos()
    {
        List<FieldError> erros = FormaDoGrupo.Conferir(
            "codigo-fora-do-formato", -1, " ", new OcorrenciasDoGrupo(3, 2, IncluiCandidato: false), [], new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre));

        erros.Select(static e => e.Error.Code).Should().Equal(
            GrupoFormularioErrorCodes.CodigoInvalido,
            GrupoFormularioErrorCodes.OrdemInvalida,
            GrupoFormularioErrorCodes.RotuloInvalido,
            GrupoFormularioErrorCodes.ContagemIncoerente,
            GrupoFormularioErrorCodes.SubitensForaDoLimite);
    }

    [Fact]
    public void Conferir_CampoComSecaoPropria_Recusa() =>
        Conferir(subitens: [("PARENTESCO_MEMBRO_FAMILIA", "DADOS", false)]).Should().ContainSingle()
            .Which.Should().Be(new FieldError("subitens[0].paginaCodigo", new DomainError(
                GrupoFormularioErrorCodes.CampoComSecaoPropria, "O campo segue a seção do grupo e não declara seção própria.")));

    [Fact]
    public void Conferir_CampoComImpedimento_RecusaSemRepetirOCodigoDoDado() =>
        Conferir(subitens: [("PARENTESCO_MEMBRO_FAMILIA", null, true)]).Should().ContainSingle()
            .Which.Should().Be(new FieldError("subitens[0].regras.impedimento", new DomainError(
                GrupoFormularioErrorCodes.CampoComImpedimento, "O campo é de membro: o impedimento é da inscrição do candidato, não de um membro.")));

    private static List<FieldError> Conferir(
        int minimo = 0,
        int? maximo = 5,
        IReadOnlyList<(string?, string?, bool)>? subitens = null,
        PredicadoDnf? exibicao = null,
        Obrigatoriedade? obrigatoriedade = null) =>
        FormaDoGrupo.Conferir(
            "COMPOSICAO",
            1,
            "Composição familiar",
            new OcorrenciasDoGrupo(minimo, maximo, IncluiCandidato: false),
            subitens ?? [("PARENTESCO_MEMBRO_FAMILIA", null, false)],
            new ExibicaoEObrigatoriedade(exibicao, obrigatoriedade ?? Obrigatoriedade.Sempre));

    private static PredicadoDnf Predicado(string dado) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
}
