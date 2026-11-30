namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O item sob o circuito de aprovação: o cadastro e o identificador.</summary>
public sealed class ItemDaProtecaoTests
{
    [Theory(DisplayName = "O cadastro do vocabulário, escrito exatamente, é aceito")]
    [InlineData("TIPO_DOCUMENTO", CadastroDoCatalogo.TipoDocumento)]
    [InlineData("DADO_DO_CANDIDATO", CadastroDoCatalogo.Dado)]
    public void Ler_CadastroValido(string cadastro, CadastroDoCatalogo esperado)
    {
        Guid id = Guid.CreateVersion7();
        List<FieldError> erros = [];

        ItemDaProtecao.Ler(cadastro, id, erros).Should().Be(new ItemDaProtecao(esperado, id));
        erros.Should().BeEmpty();
    }

    [Theory(DisplayName = "O cadastro ausente ou fora do vocabulário é recusado no campo cadastro")]
    [InlineData(null)]
    [InlineData("MODALIDADE")]
    [InlineData("dado")]
    [InlineData("tipo_documento")]
    [InlineData(" TIPO_DOCUMENTO ")]
    [InlineData(" DADO_DO_CANDIDATO ")]
    public void Ler_CadastroInvalido_RecusaNoCampo(string? cadastro)
    {
        List<FieldError> erros = [];

        ItemDaProtecao.Ler(cadastro, Guid.CreateVersion7(), erros).Should().BeNull();
        erros.Should().ContainSingle().Which.Should().Match<FieldError>(e =>
            e.Field == "cadastro" && e.Error.Code == ProtecaoDoCatalogoErrorCodes.CadastroInvalido);
    }

    [Fact(DisplayName = "O identificador ausente ou nulo é recusado como obrigatório no campo itemId")]
    public void Ler_IdentificadorAusente_RecusaComoObrigatorio()
    {
        List<FieldError> erros = [];

        ItemDaProtecao.Ler("TIPO_DOCUMENTO", null, erros).Should().BeNull();
        erros.Should().ContainSingle().Which.Should().Match<FieldError>(e =>
            e.Field == "itemId" && e.Error.Code == CodigosDeValidacao.Obrigatorio);
    }

    [Fact(DisplayName = "O cadastro inválido e o identificador ausente saem juntos, cada um no seu campo")]
    public void Ler_CadastroInvalidoEIdentificadorAusente_AcumulaAsDuas()
    {
        List<FieldError> erros = [];

        ItemDaProtecao.Ler("MODALIDADE", null, erros).Should().BeNull();
        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("cadastro", ProtecaoDoCatalogoErrorCodes.CadastroInvalido),
            ("itemId", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "O identificador vazio informado é aceito aqui: a inexistência é recusada na busca do item")]
    public void Ler_IdentificadorVazioInformado_NaoERecusadoComoObrigatorio()
    {
        List<FieldError> erros = [];

        ItemDaProtecao.Ler("TIPO_DOCUMENTO", Guid.Empty, erros).Should().Be(new ItemDaProtecao(CadastroDoCatalogo.TipoDocumento, Guid.Empty));
        erros.Should().BeEmpty();
    }
}
