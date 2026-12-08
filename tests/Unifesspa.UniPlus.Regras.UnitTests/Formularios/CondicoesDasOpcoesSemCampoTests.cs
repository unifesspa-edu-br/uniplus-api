namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class CondicoesDasOpcoesSemCampoTests
{
    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false, true)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, true, true)]
    public void Semantica_SemAlvoOuTipoCompativel_ConfereCondicao(bool temAlvo, bool temTipo, bool incompativel, bool recusada = false)
    {
        PredicadoDnf quando = Predicado("ALVO");
        RegrasLidasDoCampo regras = recusada
            ? new(null, null, [null], null) { GruposDasOpcoesRecusadas = [new(0, 0, quando, ["X"])] }
            : new(null, null, [new OpcoesPermitidas([new(quando, ["X"])])], null);
        TipoDeCampo? tipo = !temTipo ? null : incompativel ? TipoDeCampo.Texto : TipoDeCampo.EscolhaUnica;

        IEnumerable<FieldError> recusas = Conferir(temAlvo ? Alvo() : null, tipo, regras);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public void ConferirNoCampo_GrupoRecusadoAutorreferenteEIncompativel_DevolveAmbas()
    {
        RegrasLidasDoCampo regras = new(null, null, [null], null)
        { GruposDasOpcoesRecusadas = [new(0, 0, Predicado("ALVO"), null)] };

        IEnumerable<FieldError> recusas = regras.ConferirNoCampo("ALVO", TipoDeCampo.Texto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("restricoes[0]", ItemFormularioErrorCodes.RestricaoIncoerente),
            ("restricoes[0]", ItemFormularioErrorCodes.RegraAutorreferente));
    }

    [Fact]
    public void Semantica_SemAlvoEDadosCitadosDesconhecidos_DevolveCadaRecusa()
    {
        RegrasLidasDoCampo regras = new(null, null,
            [new OpcoesDasRespostas(["AUSENTE"]), new MunicipiosDaUf("OUTRO")], null);

        IEnumerable<FieldError> recusas = Conferir(null, null, regras);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("restricoes[0].dados", ItemFormularioErrorCodes.DadoDesconhecido),
            ("restricoes[1].dados", ItemFormularioErrorCodes.DadoDesconhecido));
    }

    [Fact]
    public void Semantica_ApenasValorInvalido_MantemRecusa()
    {
        RegrasLidasDoCampo regras = new(null, null, [new OpcoesPermitidas([new(null, ["X"])])], null);

        IEnumerable<FieldError> recusas = Conferir(Alvo(), TipoDeCampo.EscolhaUnica, regras);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("restricoes[0].entradas[0].valores", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public void Semantica_SemAlvoEUfInvalida_RecusaUf()
    {
        RegrasLidasDoCampo regras = new(null, null, [new MunicipiosDaUf("ALVO")], null);
        Dictionary<string, DadoDoCatalogo> catalogo = new() { ["ALVO"] = Alvo() };

        IEnumerable<FieldError> recusas = ConferenciaNoCatalogo.SemanticaDasRestricoes(null, null, regras, catalogo,
            new Dictionary<string, DescritorDadoCandidato>(), new Dictionary<string, DominioDeValores>());

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("restricoes[0].dados", ItemFormularioErrorCodes.UfDoMunicipioInvalida));
    }

    private static IEnumerable<FieldError> Conferir(DadoDoCatalogo? alvo, TipoDeCampo? tipo, RegrasLidasDoCampo regras) =>
        ConferenciaNoCatalogo.SemanticaDasRestricoes(alvo, tipo, regras, new Dictionary<string, DadoDoCatalogo>(),
            new Dictionary<string, DescritorDadoCandidato> { ["ALVO"] = DescritorDadoCandidato.Criar("ALVO", TipoDominioDado.CategoricoEstatico, ["A"]).Value! },
            new Dictionary<string, DominioDeValores>());

    private static PredicadoDnf Predicado(string dado) => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement("X")).Value!)]).Value!;

    private static DadoDoCatalogo Alvo() => new("ALVO", "Alvo", TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico,
        OrigemDado.Declarado, "CAMPO_FORMULARIO:ALVO", FonteValoresDado.Catalogo, EscopoDado.Candidato,
        true, [new("A", "Opção A", true)], ProtecaoAprovada: true);
}
