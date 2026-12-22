namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DecisaoDaHomologacaoTests
{
    private static readonly Guid Id = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static TextoSensivelCifrado Texto => TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private static OcorrenciaDoItemDoEdital Ocorrencia => OcorrenciaDoItemDoEdital.Criar(Id, "item", 1);
    private static AutoriaDoRegistro Autoria => new("conta-ficticia", "Nome fictício", Instante);
    private static DecisaoDaBanca Deferimento => new(ResultadoDaDecisaoDaHomologacao.Deferida, Id, null);

    [Theory]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Deferida, false)]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Indeferida, true)]
    public void AdmiteTextoComplementar_Resultado_RespondeConformeRegra(ResultadoDaDecisaoDaHomologacao resultado, bool esperado) =>
        DecisaoDaBanca.AdmiteTextoComplementar(resultado).Should().Be(esperado);

    [Theory]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Deferida, SentidoDoMotivo.Favoravel)]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Indeferida, SentidoDoMotivo.Desfavoravel)]
    public void SentidoDoMotivoDe_Resultado_RetornaSentido(ResultadoDaDecisaoDaHomologacao resultado, SentidoDoMotivo esperado) =>
        DecisaoDaBanca.SentidoDoMotivoDe(resultado).Should().Be(esperado);

    [Fact]
    public void SentidoDoMotivoDe_ResultadoInvalido_LancaExcecao() =>
        ((Action)(() => DecisaoDaBanca.SentidoDoMotivoDe((ResultadoDaDecisaoDaHomologacao)99))).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void RecusaDoResultado_CampoInformado_RetornaErro() =>
        DecisaoDaBanca.RecusaDoResultado("campo").Should().Be(new FieldError("campo",
            new DomainError(ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido, "Informe um resultado válido.")));

    [Fact]
    public void RecusaDoTextoNoDeferimento_CampoInformado_RetornaErro() =>
        DecisaoDaBanca.RecusaDoTextoNoDeferimento("campo").Should().Be(new FieldError("campo",
            new DomainError(ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento, "O texto complementar não é admitido no deferimento.")));

    [Theory]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Deferida, false)]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Indeferida, false)]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Indeferida, true)]
    public void Conferir_DecisaoValida_NaoRetornaErros(ResultadoDaDecisaoDaHomologacao resultado, bool comTexto) =>
        new DecisaoDaBanca(resultado, Id, comTexto ? Texto : null).Conferir().Should().BeEmpty();

    [Fact]
    public void Conferir_ResultadoIndefinido_RetornaErro() =>
        new DecisaoDaBanca(default, Id, Texto).Conferir().Should().ContainSingle().Which
            .Should().Be(DecisaoDaBanca.RecusaDoResultado("resultado"));

    [Fact]
    public void Conferir_DeferimentoComTexto_RetornaErro() =>
        new DecisaoDaBanca(ResultadoDaDecisaoDaHomologacao.Deferida, Id, Texto).Conferir().Should().ContainSingle().Which
            .Should().Be(DecisaoDaBanca.RecusaDoTextoNoDeferimento("textoComplementar"));

    [Fact]
    public void Construir_MotivoVazio_LancaExcecao() =>
        ((Action)(() => new DecisaoDaBanca(default, Guid.Empty, null).ToString())).Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Deferida, false, false)]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Indeferida, false, false)]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Indeferida, true, true)]
    public void Registrar_DecisaoValida_GuardaDados(ResultadoDaDecisaoDaHomologacao resultado, bool comTexto, bool substitui)
    {
        DecisaoDaBanca decisao = new(resultado, Id, comTexto ? Texto : null);
        Result<DecisaoDaHomologacaoDaInscricao> registro = DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Id, Id, Id, decisao, Autoria, substitui ? Id : null);
        registro.IsSuccess.Should().BeTrue();
        registro.Value!.Resultado.Should().Be(resultado);
        registro.Value.TextoComplementar.Should().Be(decisao.TextoComplementar);
        registro.Value.SubstituiId.Should().Be(substitui ? Id : null);
        registro.Value.DecididoEm.Should().Be(Instante);
    }

    [Theory]
    [InlineData(default(ResultadoDaDecisaoDaHomologacao), ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido)]
    [InlineData(ResultadoDaDecisaoDaHomologacao.Deferida, ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento)]
    public void Registrar_DecisaoInvalida_RetornaErroDaConferencia(ResultadoDaDecisaoDaHomologacao resultado, string codigo)
    {
        Result<DecisaoDaHomologacaoDaInscricao> registro = DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Id, Id, Id, new(resultado, Id, Texto), Autoria, null);
        registro.IsSuccess.Should().BeFalse();
        registro.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
    }

    [Fact]
    public void Registrar_InscricaoVazia_LancaExcecao() =>
        ((Action)(() => DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Guid.Empty, Id, Id, Deferimento, Autoria, null))).Should().Throw<ArgumentOutOfRangeException>();
    [Fact]
    public void Registrar_VersaoVazia_LancaExcecao() =>
        ((Action)(() => DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Id, Guid.Empty, Id, Deferimento, Autoria, null))).Should().Throw<ArgumentOutOfRangeException>();
    [Fact]
    public void Registrar_BancaVazia_LancaExcecao() =>
        ((Action)(() => DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Id, Id, Guid.Empty, Deferimento, Autoria, null))).Should().Throw<ArgumentOutOfRangeException>();
    [Fact]
    public void Registrar_AntecessorVazio_LancaExcecao() =>
        ((Action)(() => DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Id, Id, Id, Deferimento, Autoria, Guid.Empty))).Should().Throw<ArgumentOutOfRangeException>();
    [Fact]
    public void Registrar_OcorrenciaNula_LancaExcecao() =>
        ((Action)(() => DecisaoDaHomologacaoDaInscricao.Registrar(null!, Id, Id, Id, Deferimento, Autoria, null))).Should().Throw<ArgumentNullException>();
    [Fact]
    public void Registrar_AutoriaNula_LancaExcecao() =>
        ((Action)(() => DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Id, Id, Id, Deferimento, null!, null))).Should().Throw<ArgumentNullException>();
    [Fact]
    public void Registrar_InstantePadrao_LancaExcecao() =>
        ((Action)(() => DecisaoDaHomologacaoDaInscricao.Registrar(Ocorrencia, Id, Id, Id, Deferimento, new("conta", null, default), null))).Should().Throw<ArgumentOutOfRangeException>();
}
