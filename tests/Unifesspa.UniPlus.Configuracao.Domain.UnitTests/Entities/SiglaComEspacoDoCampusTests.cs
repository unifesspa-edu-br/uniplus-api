namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class SiglaComEspacoDoCampusTests
{
    private static Result<Campus> Criar(string sigla, string nome = "Campus") =>
        Campus.Criar(sigla, nome, "1504208", "Marabá", "PA", null, null, null, null);

    [Theory]
    [InlineData("MAR ABA")]
    [InlineData("MAR\tABA")]
    [InlineData("MAR  ABA")]
    public void Criar_SiglaComEspacoInterno_RecusaNoCampoSigla(string sigla)
    {
        Result<Campus> resultado = Criar(sigla);
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sigla", CampusErrorCodes.SiglaEspacoInternoInvalido));
    }

    [Fact]
    public void Criar_EspacosNasPontas_RemoveEspacos()
    {
        Criar(" CMB ").Value!.Sigla.Should().Be("CMB");
    }

    [Fact]
    public void ValidarAtualizacao_SiglaComEspacoInterno_Recusa()
    {
        Result resultado = Campus.ValidarAtualizacao("MAR ABA", "Campus", "1504208", "Marabá", "PA", null, null);
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sigla", CampusErrorCodes.SiglaEspacoInternoInvalido));
    }

    [Fact]
    public void Atualizar_SiglaComEspacoInterno_RecusaEPreservaSigla()
    {
        Campus campus = Criar("CMB").Value!;
        Result resultado = campus.Atualizar("MAR ABA", "Campus", "1504208", "Marabá", "PA", null, null, null, null);
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sigla", CampusErrorCodes.SiglaEspacoInternoInvalido));
        campus.Sigla.Should().Be("CMB");
    }

    [Fact]
    public void Criar_SiglaAcentuadaComEspaco_RecusaAcentuacaoEEspacoEmOrdem()
    {
        Criar("MÁR ABA").Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sigla", CampusErrorCodes.SiglaAcentuacaoInvalida),
            ("sigla", CampusErrorCodes.SiglaEspacoInternoInvalido));
    }

    [Fact]
    public void Criar_SiglaLongaComEspaco_RecusaTamanhoEEspacoEmOrdem()
    {
        Criar("ABCDEFGHIJKLMNOPQRST Á").Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sigla", CampusErrorCodes.SiglaTamanho),
            ("sigla", CampusErrorCodes.SiglaEspacoInternoInvalido));
    }

    [Fact]
    public void Criar_SiglaComEspacoENomeVazio_RecusaAmbosEmOrdem()
    {
        Criar("MAR ABA", "").Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sigla", CampusErrorCodes.SiglaEspacoInternoInvalido), ("nome", CampusErrorCodes.NomeObrigatorio));
    }
}
